import { render, screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { RecommendationRejections } from "./recommendation-rejections";

describe("RecommendationRejections", () => {
  it("WhenGatesRemovedSymbols_ShouldListThemLargestFirst", () => {
    // Arrange
    const rejections = [
      { gate: "Illiquid" as const, count: 14 },
      { gate: "BelowMargin" as const, count: 398 },
    ];

    // Act
    render(
      <RecommendationRejections symbolsConsidered={412} rejections={rejections} />,
    );

    // Assert
    expect(screen.getByText(/considered/)).toHaveTextContent(
      "412 symbols considered: 398 below the minimum margin, 14 too thinly traded",
    );
  });

  it("WhenNothingWasRejected_ShouldRenderNothing", () => {
    // Arrange
    const rejections: never[] = [];

    // Act
    const { container } = render(
      <RecommendationRejections symbolsConsidered={3} rejections={rejections} />,
    );

    // Assert
    expect(container).toBeEmptyDOMElement();
  });
});
