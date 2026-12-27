import { MarketAnalystActions } from "@/app/(plutus)/plutus/[marketId]/_components/market-analyst-actions";
import MarketOverview from "@/app/(plutus)/plutus/[marketId]/_components/market-overview";
import VolumeHeatmap from "@/app/(plutus)/plutus/[marketId]/_components/volume-heatmap";

export default async function MarketLanding({
  params,
}: {
  params: Promise<{ marketId: string }>;
}) {
  const { marketId } = await params;

  return (
    <div className="space-y-6">
      <MarketAnalystActions marketId={marketId} />

      <MarketOverview marketId={marketId} />

      <VolumeHeatmap marketId={marketId} />
    </div>
  );
}
