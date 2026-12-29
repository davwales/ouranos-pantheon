# 6. Runtime View: Hermes

## 6.1 Streaming Chat

```mermaid
sequenceDiagram
    autonumber
    participant UI as Interface
    participant EP as Hermes endpoint
    participant H as GenerateCompletionHandler
    participant R as ToolSetResolver
    participant L as AssistantToolLoop
    participant T as Tool
    participant ML as OuranosMl (Responses)
    participant DB as Postgres (schema hermes)

    UI ->> EP: send conversation (persona, model, traits, LoRA ids, active tool set, messages + earlier tool calls)
    EP ->> H: GenerateCompletionInput
    opt conversation provided
        H ->> DB: save the user message under its parent, show its branch
    end
    H ->> R: active tool set id
    R ->> DB: load tool set and its tools
    R -->> H: available tools (with set guidance) + set instructions
    H -->> UI: instructions event (composed system prompt)
    H ->> L: instructions, replayed history, offered tools
    loop until the model answers without a tool call
        L ->> ML: POST /responses (stream)
        ML -->> L: reasoning, text, function calls
        L -->> UI: reasoning / content / tool events
        opt function call
            L ->> T: invoke
            T -->> L: output
            L -->> UI: toolResult event
        end
    end
    L -->> UI: usage event
    opt conversation provided
        H ->> DB: save the reply under the message it answers, show its branch
    end
    H -->> UI: done
```

The server is stateless with respect to chat history: the client sends the whole
conversation on every request, and the handler persists only the newest turn. It saves the
user message before the reply starts and the reply when the turn ends, also when the turn
was stopped or failed, as long as the reply has text or an image. `turn` says where both go
in the conversation's message tree ([8.6](08-concepts.md#86-conversation-branches)): the id
of the message being answered, its parent, and the id of the reply. A message that is already
saved is not saved again, so a regenerated reply becomes another reply to the same message.

### Runs

```mermaid
sequenceDiagram
    autonumber
    participant A as Interface (first tab)
    participant B as Interface (reload or other device)
    participant EP as Hermes endpoints
    participant RS as ConversationRuns
    participant H as GenerateCompletionHandler

    A ->> EP: POST completions/stream (conversationId)
    EP ->> RS: Start (409 if the conversation is already running)
    RS ->> H: turn in its own service scope, on the run's stop token
    H -->> RS: events, buffered
    RS -->> A: events
    A --x EP: tab closed or connection lost
    B ->> EP: GET conversations/{id} (hasActiveRun: true)
    B ->> EP: GET conversations/{id}/run/stream
    RS -->> B: every event so far, then the live ones
    opt stop
        B ->> EP: POST conversations/{id}/run/stop
        RS ->> H: cancel
        H ->> H: save what the reply has so far
    end
    RS -->> B: stream ends, run forgotten
```

A saved conversation's turn is a **run** owned by the conversation, not by the request that
started it. `ConversationRuns` (a singleton) holds at most one run per conversation, runs the
handler in a service scope of its own, and buffers every event, so the starting request is
only the first of any number of readers. A disconnect ends a reader, never the turn; only
the stop endpoint cancels it. The Interface follows a run when a conversation loads with
`hasActiveRun`, and after a lost connection it reloads the saved messages and follows the
run again. If the saved messages lack the one it just sent, the turn never arrived, so it
keeps that message and offers to send it again. It does not know the id of a reply it only followed, so it reloads the saved
messages once more when that run ends. An unsaved chat has nothing to come back to, so its turn still lives and dies
with its request and Stop aborts that request.

## 6.2 Conversation Compaction

```mermaid
sequenceDiagram
    autonumber
    participant UI as Interface
    participant H as CompactConversationHandler
    participant ML as OuranosMl (Responses)
    participant DB as Postgres (schema hermes)

    UI ->> H: shown branch's messages, persona, model
    alt no user or assistant messages since the last summary
        H -->> UI: error event ("Nothing to compact.")
    else
        H ->> H: keep the newest messages within CompactionMaxInputCharacters
        H ->> ML: POST /responses (stream, no tools)
        ML -->> H: reasoning (ignored), text
        H -->> UI: content events
        alt stream fails or summary is empty
            H -->> UI: error event
        else
            opt conversation provided
                H ->> DB: insert Summary message under the branch's last, record summary size as token usage
            end
            H -->> UI: usage event, then complete
        end
    end
```

Compaction summarizes the last summary, if there is one, together with the user and assistant
messages after it, and stores the result as one `Summary`-role message. The summary prompt is
bounded by `CompactionMaxInputCharacters`: the last summary takes at most half of it, the newest
messages that fit the rest are kept, older ones are dropped with a note to the
model, and a single newest message that exceeds the budget on its own is truncated. Every
failure (nothing to compact, a stream error, or a summary that comes back empty because
reasoning used up the output budget) ends the stream with an `error` event and saves nothing;
the Interface removes the placeholder summary and shows the message with a Retry for that
compaction. Stop aborts the request, which also saves nothing. After a successful compaction the
conversation's token usage is the summary's size, because the summary is the whole context the
next turn starts from.

The Interface folds the events into the shared assistant turn UI. Saved replies render from
their parts; older messages without parts fall back to `<think>` tag parsing.

## 6.3 Image Generation

```mermaid
sequenceDiagram
    autonumber
    participant UI as Interface
    participant L as AssistantToolLoop
    participant T as GenerateImageTool
    participant ML as OuranosMl (/images/generations)
    participant DB as Postgres (schema hermes)

    L -->> UI: tool event (generate_image)
    L ->> T: invoke (prompt, orientation)
    T ->> ML: POST /images/generations (trigger phrases + prompt, loras, stream, save=false)
    loop until done
        ML -->> T: status / progress events
        T -->> L: progress (stage, fraction, preview)
        L -->> UI: toolProgress event
    end
    ML -->> T: completed (base64 image), done
    T ->> DB: insert generated_images row
    T -->> L: output text + image
    L -->> UI: toolResult event, then image event
    UI ->> UI: render ImageBlock from GET /api/hermes/images/{id}
```

The tool sends the active LoRAs in the typed `loras` field and prepends their trigger phrases to
the prompt (see [8.5](08-concepts.md#85-image-loras)). The tool streams from OuranosMl so status and progress events keep the connection busy
through a model load and sampling, and reports them as tool progress: the stage (queued,
loading model, generating), the fraction done and, with `ImageGeneration:Previews` on, the
image so far as an inline data URL. The model sees only the tool's short output text, never
the image. Stopping the reply cancels the request, OuranosMl interrupts SwarmUI and nothing
is stored. While the tool runs, the Interface shows the tool block with its stage, elapsed
time, a progress bar and the latest preview.

### Image Editing

```mermaid
sequenceDiagram
    autonumber
    participant UI as Interface
    participant H as GenerateCompletionHandler
    participant T as GenerateImageTool
    participant ML as OuranosMl (/images/edits)
    participant DB as Postgres (schema hermes)

    UI ->> UI: Edit (chip) or More like this on an image
    UI ->> H: completion request, user message with an image part
    H ->> DB: load prompts of the referenced images
    H ->> H: replay image refs (img_3fa9c2) and the attached prompt
    H ->> T: invoke (prompt, images?)
    T ->> T: images = attached image, listed and mentioned refs
    T ->> DB: load the images
    T ->> ML: POST /images/edits (image, reference images, trigger phrases + instruction, loras, no size)
    ML -->> T: completed (base64 image), done
    T ->> DB: insert generated_images row with source_image_id
    T -->> UI: toolResult event, then image event
```

**Edit** attaches the image to the composer as a removable chip; the user then describes the
change. **More like this** sends "More like this" with the image attached straight away, and
the tool description gives the model the instruction to use for it. Without `size`, OuranosMl
keeps the source's aspect ratio, and its random seed makes each variation differ. With no images at all the same tool draws from scratch
(`POST /images/generations`, above).
The image dialog shows "Edited from" for an edited image (`GET /api/hermes/images/{id}/details`)
and can step back through the sources.

**Attach a photo** in the composer works the same way for the user's own picture: the Interface
redraws it on a canvas (at most 2048 pixels on its longest side, as JPEG, which also drops the
photo's metadata), uploads it with `POST /api/hermes/images` and attaches the result as the
same chip. The button shows only while the active tool set enables `generate_image` or `animate_image` and
public mode is off. **Animate** on an image sends "Animate this" with the image attached.
