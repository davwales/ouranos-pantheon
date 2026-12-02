import { Typography } from "@/components/shared/typography";

type SchedulerData = {
  healthy: number;
  failed: number;
  overdue: number;
  neverRan: number;
  total: number;
};

const DATA_KEYS: (keyof SchedulerData)[] = ["healthy", "total", "overdue", "failed", "neverRan"];

const KEY_LABELS: Record<keyof SchedulerData, string> = {
  healthy: "healthy",
  total: "total",
  overdue: "overdue",
  failed: "failed",
  neverRan: "never ran",
};

const KEY_COLORS: Record<keyof SchedulerData, string> = {
  healthy: "text-green-600 dark:text-green-400",
  total: "text-muted-foreground",
  overdue: "text-amber-600 dark:text-amber-400",
  failed: "text-red-600 dark:text-red-400",
  neverRan: "text-muted-foreground",
};

export function SchedulerHealthDetail({ data }: { data: Record<string, unknown> }) {
  const schedulerData = data as unknown as SchedulerData;
  const presentKeys = DATA_KEYS.filter((key) => Object.hasOwn(schedulerData, key));

  if (presentKeys.length === 0) {
    return null;
  }

  return (
    <div
      className="flex items-center gap-2 flex-wrap"
      aria-label={`${schedulerData.healthy || 0} healthy, ${schedulerData.overdue || 0} overdue, ${schedulerData.failed || 0} failed, ${schedulerData.neverRan || 0} never ran`}
    >
      {presentKeys.map((key, index) => (
        <span key={key} className="flex items-center gap-2">
          {index > 0 && <span className="text-muted-foreground" aria-hidden="true">·</span>}
          <Typography variant="small" className={KEY_COLORS[key]}>
            {schedulerData[key]} {KEY_LABELS[key]}
          </Typography>
        </span>
      ))}
    </div>
  );
}
