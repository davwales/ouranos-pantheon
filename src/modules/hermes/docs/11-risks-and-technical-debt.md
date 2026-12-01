# 11. Risks and Technical Debt: Hermes

Module-scoped items. Platform-wide risks stay in
[platform Section 11](../../../../docs/architecture/11-risks-and-technical-debt.md).

| # | Item | Where | Risk / impact | Proposed severity |
|---|------|-------|---------------|-------------------|
| HERMES-D1 | **GPU contention between chat and image generation**: SwarmUI and the LLM backend may share one GPU, and nothing coordinates them | `Features/Assistants/Tools/GenerateImage`, OuranosMl | A generation can be slow while the chat model is loaded, or evict it so the next reply pays a model load | Medium |
| HERMES-D2 | **Previews travel inline**: with `ImageGeneration:Previews` on, each preview is a base64 data URL inside a `toolProgress` event | `ImageTool`, `AssistantToolLoop` | About 10 KB per preview and a few dozen per image; fine on a local network, heavy on a metered connection, which is why previews default to off | Low |
| HERMES-D3 | **Images stored in Postgres**: generated images are `bytea` rows in the main database | `generated_images`, `PurgeImagesJob` | Saved conversations with many images grow the database and its backups; fine at personal scale, revisit with object storage if volume grows | Low |
| HERMES-D4 | **Runs live in gateway memory**: a running turn and its buffered events exist only in the process that started it | `Features/Conversations/Runs` | A gateway restart ends running turns and keeps only their user message; a second gateway instance would not see the first one's runs. Fine for a single instance | Low |
