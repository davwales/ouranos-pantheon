import { Progress } from "@/components/ui/progress";
import { type AssistantToolProgress } from "@/lib/api/assistant";

// How far a running tool is: a bar when it knows, and its result so far when it sends previews.
export function ToolProgress({ progress }: { progress: AssistantToolProgress }) {
  const percent = progress.fraction === null ? null : Math.round(progress.fraction * 100);

  if (percent === null && !progress.previewUrl) {
    return null;
  }

  return (
    <div className="flex flex-col gap-2 px-3 pb-3">
      {percent !== null && (
        <div className="flex items-center gap-2">
          <Progress value={percent} aria-label={progress.stage} className="h-1.5" />
          <span className="w-9 shrink-0 text-right text-xs tabular-nums text-muted-foreground">
            {percent}%
          </span>
        </div>
      )}
      {progress.previewUrl && (
        // A preview is an inline data URL, which next/image cannot optimise.
        // eslint-disable-next-line @next/next/no-img-element
        <img
          src={progress.previewUrl}
          alt="Preview of the result so far"
          className="w-full max-w-md rounded-lg border bg-muted"
        />
      )}
    </div>
  );
}
