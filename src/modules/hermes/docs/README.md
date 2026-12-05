# Hermes Module

Hermes is the chat interface over locally hosted LLMs: conversations organized in folders,
reusable personas and traits, model configurations, image LoRAs, streaming completions and
compaction.

This is the module's arc42 entry point, refining the platform's building block view
([platform Section 5](../../../../docs/architecture/05-building-block-view.md)) one level
down. Platform-wide concepts are described in the
[platform documentation](../../../../docs/architecture/README.md).

## Contents

| Section | Focus |
|---------|-------|
| [5. Building Block View](05-building-block-view.md) | The module's feature slices |
| [6. Runtime View](06-runtime-view.md) | Streaming chat, image generation |
| [8. Concepts](08-concepts.md) | Public mode, reply parts and history replay, tool calling and tool sets, generated images, image LoRAs |
| [11. Risks and Technical Debt](11-risks-and-technical-debt.md) | Module risks (`HERMES-D*`) |
| [12. Glossary](12-glossary.md) | Hermes ubiquitous language |
| [Decisions](adr/README.md) | Module ADR log (`HERMES-ADR-*`) |

## Responsibilities

- Persist conversations, messages, folders, personas, traits, LoRAs, tool sets and model
  configurations
- Stream chat replies (reasoning, text and tool calls) and conversation compaction from
  OuranosMl over SSE
- Generate images for the chat model through OuranosMl, accept photos the user uploads, and
  serve both to the Interface
- Keep the lists of available models and image LoRAs in sync with OuranosMl
- Limit reads to public entities and reject writes while public mode is on

## Context

| Neighbour | Channel | Purpose | Code entry point |
|-----------|---------|---------|------------------|
| OuranosMl | Outbound HTTP (OpenAI-compatible Responses, model list, streamed `/images/generations`, `/images/edits` and `/images/animations`, `/images/loras`, `/images/models`) | Chat, compaction, conversation naming, model and LoRA sync, image generation, editing and animation | `Features/Conversations/`, `Features/Models/`, `Features/Loras/`, `Features/Assistants/Tools/` |
| Flagsmith | Outbound HTTP (via the Shared module's client) | `hermes.public_mode` flag | Read handlers, `Shared/PublicMode/` |
| Interface | Inbound REST + SSE | Hermes pages under `src/apps/interface/src/app/hermes/` | Every `*Endpoint.cs` |

Code paths are relative to `Ouranos.Pantheon.Modules.Hermes/`. Hermes depends only on the
shared kernel.

## Provided Interfaces

- **REST**: routes under `/api/hermes/...`, one Bruno request per endpoint in
  `bruno/ouranos-pantheon/collections/API/Hermes/`.
- **SSE**: chat completion (the shared assistant event contract, see the
  [Shared concepts](../../shared/docs/08-concepts.md)) and conversation compaction.
- **Messages**: none.

Saving a conversation without a name names it after the user's first message, so the save never
waits on a model. `POST /api/hermes/conversations/{id}/name` then replaces that with a title
generated from the opening of the shown branch, and returns the resulting name with whether it
was generated. Naming is best-effort: when the model fails or returns nothing the conversation
keeps its name, and one renamed while the title was being generated keeps the user's name. The
interface calls it once after saving and again whenever a new name is requested for a saved
conversation, and types a changed name into the page header and breadcrumb.

### Scheduled Jobs

| Job | Schedule | Purpose |
|-----|----------|---------|
| `SyncModelsJob` | hourly | Sync available LLM models from OuranosMl; keeps the catalogue and config availability when OuranosMl lists none |
| `SyncLorasJob` | hourly | Sync the image server's LoRAs into the available-LoRA catalogue; keeps it when OuranosMl lists none |
| `PurgeImagesJob` | hourly (minute 15) | Delete generated images no saved conversation references once older than the unsaved retention |

## Persistence

Schema `hermes` (EF Core, `HermesDbContext`), plain relational. Assistant replies keep their
ordered parts in `message_parts`, one table for every part kind (table-per-hierarchy on
`kind`). Generated images and uploaded photos are stored as `bytea` in `generated_images` and served by
`GET /api/hermes/images/{imageId}`, and an edited image keeps its source in `source_image_id`; see [8.4](08-concepts.md#84-generated-images) for their
lifetime. The synced LoRA catalogue lives in `available_loras`; LoRA configs live in `loras`
(matched to the catalogue by `identifier`) and attach to conversations through the
`conversation_lora` join table, like traits. Tool sets live in `tool_sets`, with their enabled
tools in `tool_set_tools` (unique per set on source and name). `PUT /api/hermes/conversations/{id}` sets every
metadata field exactly (a `null` `folderId` means the root folder) but keeps the name when `name`
is omitted and replaces the messages only when `messages` is supplied, so metadata updates leave
a generated name and turns persisted by completions untouched. Messages form a tree
(`messages.parent_id`), and `conversations.active_message_id` names the branch that is shown;
see [8.6](08-concepts.md#86-conversation-branches).

## Configuration

`Ouranos:Hermes` (`HermesOptions`): conversation-naming prompt, model, reasoning effort and max
tokens, and the compaction prompt, temperature, max tokens and reasoning effort.
`CompactionMaxInputCharacters` (default 32000; zero or negative uses the default) bounds the
conversation history sent for compaction. Conversation naming uses the platform default model
(`ModelDefaults`) rather than the conversation's own, with reasoning off;
`ConversationNameModel` overrides it, and `ConversationNameMaxInputCharacters` (default 2000)
bounds the excerpt sent. A blank or non-positive naming setting uses its default.

`Ouranos:Hermes:ImageGeneration` (`HermesImageGenerationOptions`): `IsEnabled` (default
true; off also skips the LoRA sync), `Model` (null uses OuranosMl's default image model; LoRA
compatibility is judged against it), `UnsavedRetention` (default
24 hours), `MaxPromptLength` (default 1000), `Previews` (default false; streams the image as
it forms to the chat while a tool draws it), `MaxUploadBytes` (default 10 MB, the largest
photo `POST /api/hermes/images` accepts) and `SquareSize`, `PortraitSize` and
`LandscapeSize` (`Width`/`Height` per orientation; defaults 1024x1024, 832x1216 and
1216x832, which suit SDXL- and Flux-class models). Editing with `generate_image` needs a model
that edits by instruction (Flux.2). `Animation` configures `animate_image`: `Model` (an OuranosMl
image-to-video model; the tool is unavailable while it is unset) and `Frames` (default 49;
null uses the model's default).

Per-chat model settings live on each model config, not in configuration: system prompt,
temperature, max tokens, context window and the default tool set. Reasoning effort is a
per-conversation setting the user can change mid-chat, as are the active tool set and image
LoRAs.
