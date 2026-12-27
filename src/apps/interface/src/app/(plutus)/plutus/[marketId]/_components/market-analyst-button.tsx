import { AssistantButton } from "@/components/shared/ai-assistant";
import { Typography } from "@/components/shared/typography";
import { type AssistantActionHandlers } from "@/lib/api/assistant";
import { MARKET_ANALYST_ENDPOINT } from "@/app/(plutus)/_api/plutus";
import { type MarketAnalystContext } from "@/app/(plutus)/_api/plutus-types";

export function MarketAnalystButton({
  context,
  suggestions,
  actions,
}: {
  context: MarketAnalystContext;
  suggestions: string[];
  actions?: AssistantActionHandlers;
}) {
  return (
    <AssistantButton
      title="Market Analyst"
      description="Ask about the market activity and the symbols you are viewing."
      assistantName="Market Analyst"
      placeholder="Ask about this market..."
      endpoint={MARKET_ANALYST_ENDPOINT}
      context={context}
      emptyState={
        <Typography variant="muted">
          Ask anything about what you see on this page, or start with a suggestion.
        </Typography>
      }
      suggestions={suggestions}
      actions={actions}
    />
  );
}
