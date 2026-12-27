import { MarketRedirectView } from "@/app/(plutus)/_components/market-redirect-view";

export default async function Plutus({
  searchParams,
}: {
  searchParams: Promise<{ view?: string | string[] }>;
}) {
  const { view } = await searchParams;

  return <MarketRedirectView view={view} />;
}
