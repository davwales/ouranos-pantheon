import { type AssistantChatImagePart } from "@/components/shared/ai-assistant/assistant-chat-parts";
import AutosizeTextarea from "@/components/shared/autosize-textarea";
import { Button } from "@/components/ui/button";
import { apiUrl } from "@/lib/api-client";
import { ImagePlus, X } from "lucide-react";
import { ChangeEvent, useEffect, useRef } from "react";

const PHOTO_TYPES = "image/png,image/jpeg,image/webp";

export default function ChatInput({
  inputText,
  isGenerating,
  isEditing,
  editLabel = "Save",
  onInputChange,
  onNewMessage,
  onUpdateMessage,
  onCancelEdit,
  onStop,
  attachment = null,
  onRemoveAttachment,
  onAttachPhoto,
  isAttachingPhoto = false,
  className,
  ...props
}: React.ComponentProps<"form"> & {
  inputText: string;
  isGenerating: boolean;
  isEditing: boolean;
  /** What submitting an edit does, on its button. */
  editLabel?: string;
  onInputChange: (value: string) => void;
  onNewMessage: () => void;
  onUpdateMessage: () => void;
  onCancelEdit?: () => void;
  onStop?: () => void;
  attachment?: AssistantChatImagePart | null;
  onRemoveAttachment?: () => void;
  /** Left out when the chat cannot use a photo, which hides the button. */
  onAttachPhoto?: (file: File) => void;
  isAttachingPhoto?: boolean;
}) {
  const formRef = useRef<HTMLFormElement>(null);
  const photoInputRef = useRef<HTMLInputElement>(null);

  // Picking an image to edit moves straight on to describing the change.
  useEffect(() => {
    if (attachment) {
      formRef.current?.querySelector("textarea")?.focus();
    }
  }, [attachment]);

  const handleSubmit = (e: React.FormEvent<HTMLFormElement>) => {
    e.preventDefault();

    if (isEditing) {
      onUpdateMessage();
    } else {
      onNewMessage();
    }
  };

  const handleInputChange = (event: ChangeEvent<HTMLTextAreaElement>) => {
    return onInputChange(event.target.value);
  };

  const handlePhotoPicked = (event: ChangeEvent<HTMLInputElement>) => {
    const file = event.target.files?.[0];
    // Cleared so picking the same photo again still fires a change.
    event.target.value = "";
    if (file) {
      onAttachPhoto?.(file);
    }
  };

  const handleKeyDown = (e: React.KeyboardEvent<HTMLTextAreaElement>) => {
    if (e.key === "Enter" && !e.shiftKey) {
      e.preventDefault();
      if (!isGenerating && inputText.trim()) {
        formRef.current?.requestSubmit();
      }
    } else if (e.key === "Escape" && attachment && !inputText) {
      e.preventDefault();
      onRemoveAttachment?.();
    }
  };

  const inputPlaceholder = isEditing
    ? "Editing message..."
    : attachment
      ? "Say what to do with this image..."
      : "Type your message...";
  const placeholder = isGenerating
    ? "Generating response..."
    : inputPlaceholder;

  return (
    <form
      {...props}
      ref={formRef}
      onSubmit={handleSubmit}
      className={`flex items-center gap-4 ${className}`}
    >
      <div className="flex min-w-0 flex-1 flex-col gap-2">
        {attachment && !isEditing && (
          <div className="flex w-fit max-w-full items-center gap-2 rounded-lg border bg-muted/40 p-1 pr-1.5 text-sm">
            {/* Generated images come from the gateway on a host resolved at runtime, which next/image cannot allow-list. */}
            {/* eslint-disable-next-line @next/next/no-img-element */}
            <img
              src={apiUrl(attachment.url)}
              alt=""
              className="size-10 shrink-0 rounded object-cover"
            />
            <span className="min-w-0">
              <span className="block font-medium">Attached image</span>
              <span className="line-clamp-1 text-muted-foreground">{attachment.altText}</span>
            </span>
            <Button
              type="button"
              variant="ghost"
              size="icon-xs"
              aria-label="Remove image"
              onClick={onRemoveAttachment}
              className="shrink-0"
            >
              <X aria-hidden />
            </Button>
          </div>
        )}
        <AutosizeTextarea
          value={inputText}
          onChange={handleInputChange}
          onKeyDown={handleKeyDown}
          placeholder={placeholder}
          disabled={isGenerating}
          className="min-h-16 max-h-64"
        />
      </div>
      {onAttachPhoto && !isEditing && (
        <>
          <input
            ref={photoInputRef}
            type="file"
            accept={PHOTO_TYPES}
            aria-label="Photo to attach"
            onChange={handlePhotoPicked}
            className="hidden"
          />
          <Button
            type="button"
            variant="outline"
            size="icon"
            aria-label="Attach a photo"
            disabled={isGenerating || isAttachingPhoto}
            onClick={() => photoInputRef.current?.click()}
            className="shrink-0"
          >
            <ImagePlus aria-hidden />
          </Button>
        </>
      )}
      {isEditing ? (
        <div>
          <Button
            color="primary"
            disabled={isGenerating || !inputText.trim()}
            type="submit"
            className="w-full"
          >
            {editLabel}
          </Button>
          <Button
            variant="outline"
            color="secondary"
            onClick={onCancelEdit}
            disabled={isGenerating}
            type="button"
            className="w-full mt-2"
          >
            Cancel
          </Button>
        </div>
      ) : isGenerating && onStop ? (
        <div className="h-fit">
          <Button variant="outline" type="button" onClick={onStop} className="h-fit">
            Stop
          </Button>
        </div>
      ) : (
        <div className="h-fit">
          <Button
            color="primary"
            disabled={isGenerating || !inputText.trim()}
            type="submit"
            className="h-fit"
          >
            Send
          </Button>
        </div>
      )}
    </form>
  );
}
