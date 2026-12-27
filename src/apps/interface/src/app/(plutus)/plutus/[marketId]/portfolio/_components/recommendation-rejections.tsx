import { type RecommendationRejection } from "@/app/(plutus)/_api/plutus";
import { RECOMMENDATION_GATE_LABELS } from "./recommendation-constants";

export function RecommendationRejections({
  symbolsConsidered,
  rejections,
}: {
  symbolsConsidered: number;
  rejections: RecommendationRejection[];
}) {
  if (rejections.length === 0) {
    return null;
  }

  const reasons = [...rejections]
    .sort((a, b) => b.count - a.count)
    .map((r) => `${r.count.toLocaleString()} ${RECOMMENDATION_GATE_LABELS[r.gate]}`)
    .join(", ");

  return (
    <p className="text-sm text-muted-foreground">
      {symbolsConsidered.toLocaleString()} symbol
      {symbolsConsidered === 1 ? "" : "s"} considered: {reasons}
    </p>
  );
}
