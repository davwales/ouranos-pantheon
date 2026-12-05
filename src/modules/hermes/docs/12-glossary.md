# 12. Glossary: Hermes

The ubiquitous language of the Hermes bounded context. Platform and technical terms are in
the [platform glossary](../../../../docs/architecture/12-glossary.md).

| Term | Definition |
|------|------------|
| **Persona** | A reusable assistant personality (name, description, personality, scenario) selected when a conversation is created |
| **Model config** | A named configuration of an available model (system prompt, sampling settings and default tool set); marked unavailable when the model disappears from OuranosMl |
| **Trait** | A named, reusable system-prompt fragment attached to a conversation and merged with the persona and model config when the system prompt is built |
| **Conversation** | A chat thread with an LLM using one persona and model config at a chosen reasoning effort; tracks token usage and may sit in a folder |
| **Message** | An individual message within a conversation (system, user, assistant or summary role) |
| **Branch** | One path through a conversation's message tree, from a first message to a last. Messages that share a parent are alternatives, and each starts a branch of its own |
| **Active message** | The message whose branch a conversation shows (`Conversation.ActiveMessageId`) |
| **Run** | One turn of a saved conversation while it is being generated, held in memory by the gateway apart from any request so it survives a reload or a lost connection |
| **Message part** | One ordered piece of a saved message: reasoning, text, a tool call, an image or a tool limit note in a reply, or an image a user message refers to |
| **Tool set** | A named collection of enabled tools, each with optional additional description appended to the tool's own, plus optional instructions appended to the system prompt when its tools are offered |
| **Tool source** | Where a tool set's tools come from (`ToolSource`); only `Native` exists today |
| **Native tool** | A tool implemented in Hermes itself and registered in code (today `generate_image` and `animate_image`), as opposed to tools from external sources such as MCP servers |
| **Active tool set** | The one tool set a conversation currently offers the model (or none); starts as the model config's default tool set and can be switched mid-chat |
| **Generated image** | An image the chat model made with the `generate_image` or `animate_image` tool, stored in `generated_images` and kept only while a saved conversation references it |
| **Uploaded photo** | A photo the user added to a chat (`POST /api/hermes/images`), stored beside generated images with an empty prompt and usable as the source of an image tool |
| **Image part** | The message part that places a generated image in a reply, or attaches an earlier image or an uploaded photo to a user message |
| **Image ref** | The short id (`img_3fa9c2`) the model names an image in the chat by, cut from the image's own id so it never changes |
| **Source image** | The image an edited image was changed from (`GeneratedImage.SourceImageId`), shown as "Edited from" in the image dialog |
| **Clip** | A short animation `animate_image` made from an image, stored and shown as an animated image (WebP) rather than a video file |
| **LoRA** | A config for one available LoRA (name, weight, trigger phrase) that a conversation can switch on to restyle its images; reads as unavailable when its LoRA leaves the image server |
| **Available LoRA** | A LoRA on the image server, discovered by the hourly sync job, with its compat class and whether it suits the configured image model |
| **Unsaved retention** | How long an image no saved conversation references survives before `PurgeImagesJob` deletes it (24 hours by default) |
| **Folder** | Nestable container for conversations (`ParentFolderId`), at most `Folder.MaxDepth` levels deep; a move that would push the moved subtree past it is rejected |
| **Compaction** | Summarizing a conversation's messages since the last summary into a single `Summary`-role message so long chats fit the context window; streamed over SSE |
| **Available model** | An LLM served by OuranosMl, discovered by the hourly sync job |
| **Default** | `IsDefault` on a persona or model config: the one preselected for new conversations |
| **Public mode** | Flagsmith flag `hermes.public_mode`: when on, Hermes read endpoints return only items marked `IsPublic` (and not under a private folder) and writes return 403 |
