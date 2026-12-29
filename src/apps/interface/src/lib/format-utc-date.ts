/** Formats a date without a time of day, which the API sends as midnight UTC. */
export function formatUtcDate(value: string): string {
  return new Date(value).toLocaleDateString(undefined, { timeZone: "UTC" });
}
