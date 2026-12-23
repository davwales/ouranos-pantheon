# 8. Concepts: Hermes

## 8.1 Public Mode

Hermes reads the Flagsmith flag `hermes.public_mode` through `IFlagsmithClient`
([ADR 0012](../../../../docs/adr/0012-feature-flags-via-flagsmith.md)). While it is enabled,
the read handlers (conversations, folders, personas, traits, models) return only entities
whose `IsPublic` is set and treat the others as not found.

- **Folders hide their subtree.** A folder or conversation is visible only when it and every
  folder above it are public (`FolderVisibility`), so a private folder hides everything below
  it, whatever the descendants' own flags say. Folder conversation and subfolder counts count
  only visible children. Generated images follow the conversations that show them.
- **Stored data is read-only.** Every create, update and delete endpoint is marked with
  `DisabledInPublicMode()`, an endpoint filter (`PublicModeWriteFilter`) that answers 403. Chat
  completion and compaction stay open for unsaved chats but are rejected when they name a
  saved conversation, because they would append to it. Visitors can chat, not save.
- **The Interface asks first.** `usePublicMode()` reads the flag through the app-wide
  `useFeatureFlag` (Shared module, `GET /api/feature-flags`), treating it as on until the flags
  have loaded, and the Interface hides its create, edit, save, move and delete controls while
  it is on. A saved conversation opens as an unsaved copy that can be continued but not saved.

Public mode fails closed: the gateway's base `appsettings.json` lists `hermes.public_mode` as
enabled under `Ouranos:Flagsmith:DefaultFlags`, so while Flagsmith is unreachable reads are
limited to public entities and writes are rejected, instead of failing.

## 8.2 Reply Parts and History Replay

An assistant reply is saved as `Message.Content` plus its ordered `MessagePart`s: reasoning,
text, tool calls (with status and output) and images. A user message has only image parts,
for the earlier images it refers to. `Content` is the source of truth for the
reply's text: compaction, naming and editing use it, and text parts exist only so a reloaded
reply renders with its reasoning and tool calls in the order they streamed. Parts are typed
rows in one table-per-hierarchy table rather than JSON, because EF Core's JSON columns cannot
hold a polymorphic type.

When a conversation is resent, each earlier reply's tool calls are replayed to the model as
`function_call` / `function_call_output` items before the reply's text, with outputs capped
like live tool output, so the model can build on what its tools returned. Reasoning is not
replayed.

**Image refs.** The model names an image by a short id cut from the image's own id
(`img_3fa9c2`), so a ref is known the moment the image exists, is the same on every turn and
survives edited or deleted messages. The model meets it in two places: the output of the tool
call that made the image (`Created image img_3fa9c2.`), and a user message with an image,
which is replayed as `[Attached image img_3fa9c2: "<prompt>"]` before its text so the model
knows what it shows. An uploaded photo has no prompt and the chat model cannot see images, so
its attachment line says so and tells the model not to describe it, only to pass on the
change the user asks for: a guessed description in an edit instruction makes the image model
redraw the photo to match. An output stored before tools named their image gains
` It is image img_3fa9c2.` on replay. A ref is
matched without its prefix or case, an unknown one fails with the list of refs and prompts to
pick from, and images that no longer exist have no ref.

## 8.3 Tool Calling

Hermes chat runs on the shared assistant tool loop (`AssistantToolLoop`), so it uses the same
tool abstraction, limits and event contract as the module assistants. Tools are typed to
`IConversationScope` and registered for `HermesChatContext` with `AddAssistantTool`. Hermes
has no page to apply proposals, so tool actions are ignored and tools answer through their
output, plus an optional image.

Which tools a reply may call is decided by **tool sets**, not by the tools themselves. A tool
set names the tools it enables, each identified by its source and name, and can add guidance
at two levels: an additional description appended to a tool's own description, and
instructions appended to the system prompt. That lets one set tell the model to draw freely
while another draws only on request, so tool descriptions stay neutral about when to call them.

- A model config has an optional **default tool set**; models without one get no tools, since
  small models may not support function calling.
- Each conversation has exactly one **active tool set** (or none), saved on the conversation
  and sent with every completion request. Choosing a model in the conversation settings resets
  it to that model's default, and the user can switch it mid-chat.
- `ToolSetResolver` loads the active set, asks each `IHermesToolSource` to resolve its entries
  (only `NativeToolSource` today; MCP servers are planned as another source), wraps each tool
  so its description carries the set's guidance, and drops tools whose `IsAvailable` is false.
  An unknown set means no tools rather than a failed reply.
- When tools are offered, the instructions are the system prompt, then the fixed
  `ToolInstructions` line, then the set's instructions.
- A set can override the tool loop's limits (`ToolLimits`: tool rounds, calls per round and
  tool output characters, each within a validated range); a limit left empty keeps the
  `ModelDefaults` value, which was tuned for the small page-assistant model. A reply that runs
  out of tool rounds while the model still wants tools gets a `ToolLimitMessagePart`, which the
  chat shows as "Stopped after N tool rounds", live and after a reload.
- Deleting a tool set clears it from the models and conversations that used it.

Reasoning effort belongs to the conversation, not the model config, so the user can raise or
lower it mid-chat without editing a shared model config. Unset sends no reasoning block and
leaves the model at its own default. Reasoning tokens count against the model config's max
tokens, which defaults to the shared model default when unset. The conversation's recorded
total token count is the context the last model round filled, not the sum over tool rounds.

## 8.4 Generated Images

The `generate_image` tool asks OuranosMl for one image per call and stores it in
`generated_images`; the reply references it with an image part (`ImageMessagePart`) placed
after the tool call. The tool delivers at most one image per reply
(`IsSingleDeliveryPerReply`), because each generation can take minutes. A call without images
draws the prompt from scratch.

**Editing.** A call with images works from them by instruction through OuranosMl
(`POST /images/edits`, without `strength`), which hands the images to an edit model (Flux.2)
next to the prompt. The prompt therefore says only what to change ("add a man beside her"),
and everything else stays; img2img, used before, could not add or remove things without
redrawing the rest, and needed a description of the whole image, which an uploaded photo
does not have. `images` lists the refs to use: first the image to change, then up to
five more to take people, objects or styles from. An image the user attached is the one to
change unless the model placed it in the list itself, and refs the instruction mentions are
added to the list. The result keeps the first image's shape; the orientation only applies
when drawing from scratch, because small models fill it in on every call. The image model knows
its images only by position, so refs in the instruction are rewritten to `image 1`,
`image 2`, ... before it is sent and stored. The new image records the image it changed in
`SourceImageId`, without a foreign key, so the dialog can link to it while it exists.
Drawing and editing are one tool because the same request serves both ("a new photo of the
dog in this picture" is neither a pure edit nor from scratch), and two tools left the model to
pick the wrong one. With an image model that cannot edit by instruction, OuranosMl falls back
to img2img and the instruction is read as a description, so editing needs Flux.2.

**Animating.** The `animate_image` tool turns an image into a short clip with an OuranosMl
image-to-video model (`POST /images/animations`). Its source is the image the user
attached, else the ref the model names, else the latest image, and the model writes only the
motion. The clip comes back as an animated WebP, so it is a
`GeneratedImage` like any other: the same table, endpoints, image part and `<img>` in the
Interface, with nothing video-specific anywhere. Its stored prompt is the source's prompt plus
the motion, so a later edit still knows what the picture shows. Animated WebP is large (a few
megabytes per second of clip), which is why `ImageGeneration:Animation:Frames` defaults to a
two-second clip. The tool is available only while `ImageGeneration:Animation:Model` is set.

An image can be the whole reply, for example to illustrate a scene the model has already
described. The tool's output tells the model the user already sees the image and not to
describe it unless asked, and a reply with an image but no text is saved with empty content;
history replay then sends only its tool call.

**Uploads.** `POST /api/hermes/images` stores a photo the user picked as a `GeneratedImage`
with an empty prompt and model, which is what marks it as uploaded. From there it is an image
like any other: the user message that attaches it carries an image part, it gets an image ref,
the image tools can use it as their source and it follows the same lifetime and access rules.
The body is JSON (`content` as base64, plus `width` and `height`), like OuranosMl's image
endpoints. The Interface downscales the photo in the browser first, so it sends the size
rather than Hermes decoding the image; Hermes checks the file signature (PNG, JPEG or WebP,
the formats OuranosMl edits) and `ImageGeneration:MaxUploadBytes`.

**Lifetime.** An image is kept only while a message part references it, from an assistant
reply or a user message that attached it, and unsaved chats have no message rows, so their
images are unreferenced. `PurgeImagesJob` deletes every
unreferenced image older than `UnsavedRetention` (24 hours by default). That one rule covers
abandoned unsaved chats, branches dropped by delete, and deleted conversations. A reply on a
branch that is not shown still references its images, so they are kept.
Saving an unsaved chat within the window writes its image parts, which keeps the images.
OuranosMl is called with `save=false`, so SwarmUI keeps no copy either.

Image parts have no foreign key to `generated_images`: saving a chat whose images already
expired must still succeed, so the part stays and the Interface shows "This image is no
longer available" when the image returns 404.

**Access.** `GET /api/hermes/images/{imageId}` serves the bytes with a one-day private cache,
and `GET /api/hermes/images/{imageId}/details` its prompt, model, seed and source.
In public mode an image referenced by a private conversation, or one under a private folder, is
treated as not found; an unreferenced image belongs to an unsaved chat and is reachable only
by its unguessable id.

**Model output.** Markdown images in replies render as links, so a model that makes up an
image URL cannot make the page load third-party content.

## 8.5 Image LoRAs

**Catalogue.** `SyncLorasJob` mirrors OuranosMl's `GET /images/loras` into `available_loras`
every hour: id, title, compat class, default weight, trigger phrase and usage hint. It also reads
`GET /images/models` and marks each LoRA compatible unless its compat class differs from the
configured image model's (`ImageGeneration:Model`, else OuranosMl's default); an unknown class on
either side counts as compatible. An empty list or a failed call leaves the catalogue as it was,
because that is likelier a restarting image server than every LoRA being removed.

**Configs.** A LoRA config (`/api/hermes/loras`) picks one catalogue LoRA (at most one config each,
409 otherwise) and adds a display name, a weight between -2 and 2, an editable trigger phrase and
the public flag; the form prefills them from the catalogue. Configs are never deleted by the
sync: reads join the catalogue on the identifier and report `isUnavailable` (no longer listed)
and `isIncompatible`. The conversation settings list the configs whenever the active tool set
enables `generate_image`, with the same badges; an unavailable one can only be
switched off. The active ones are saved with the conversation (`conversation_lora`), and the
completion request sends their ids.

**Generation.** The completion handler loads the active configs, skips unavailable ones (OuranosMl
rejects unknown LoRAs, which would fail the whole image) and puts the rest on the tool context
(`IConversationScope.ImageLoras`). Both image tools send them in OuranosMl's typed `loras` field
and prepend each trigger phrase the prompt doesn't already contain. The chat model never sees the
LoRAs: phrases are added after the prompt is capped at `MaxPromptLength` (on a word boundary,
without dangling separators or a half tag), and the stored prompt and alt text keep the model's
own wording, so "more like this" doesn't repeat them. An
incompatible LoRA is still sent if the user switched it on; OuranosMl only logs a warning.


## 8.6 Conversation Branches

A conversation's messages form a tree. Every message names the one it follows
(`Message.ParentId`), messages that share a parent are alternatives, and a path from a first
message to a last is a **branch**. The conversation shows one branch at a time, named by its
**active message** (`Conversation.ActiveMessageId`). Unsaved chats hold the same tree in the
Interface only.

**When a branch starts.** Whenever an action would otherwise replace what is there:

- Retrying a reply (or a summary) writes a new one beside it. The original and everything
  that followed it stay on their branch.
- Editing a user message sends the new text as a message beside the original and answers it.
  Editing a reply or a summary is a correction, not a new question, and changes it in place.

Deleting a message deletes its branch, the message and everything that follows it, and the
newest alternative beside it is shown instead. Where a message has alternatives the Interface
shows a `‹ 2/3 ›` switcher on it; switching shows the newest branch through the chosen one.
Everything else (the model's input, compaction, naming) works on the shown branch alone.

**Ids.** The Interface chooses message ids, so it can name a message's parent before either
is saved and never has to wait for a turn to learn them. A completion and a compaction say
where their messages go (`turn`, `summaryMessageId` / `parentMessageId`), and
`PUT /api/hermes/conversations/{id}` with `activeMessageId` switches branch.

**Edits and deletions from an outdated tab.** The same conversation can be open in several tabs,
so a client never sends the message list, only its one change:
`PUT` or `DELETE /api/hermes/conversations/{id}/messages/{messageId}`. A deletion also takes the
messages that follow, so it names the newest one it expects to delete (`lastMessageId`). When
newer ones have been added, the API answers 409 and deletes nothing, and the Interface reloads
the conversation.

**Shown branch.** `SortOrder` is a message's place among all of the conversation's messages in
the order they were written, so a message always sorts after its parent. The active message is
normally the end of a branch. While a reply is generated it is the message being answered,
and it stays there if the reply says nothing. After its branch is deleted it is the message
before it. In both cases the Interface shows the newest branch through it. It has no foreign
key, because messages already reference their conversation.
