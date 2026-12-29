import { formatUtcDate } from "@/lib/format-utc-date";
import { afterEach, describe, expect, it, vi } from "vitest";

describe("formatUtcDate", () => {
  afterEach(() => {
    vi.unstubAllEnvs();
  });

  it("WhenTheUserIsWestOfUtc_ShouldKeepTheDay", () => {
    // Arrange
    vi.stubEnv("TZ", "America/Chicago");

    // Act
    const formatted = formatUtcDate("2026-01-15T00:00:00Z");

    // Assert
    expect(new Date("2026-01-15T00:00:00Z").getDate()).toBe(14);
    expect(formatted).toContain("15");
  });
});
