import { RecentConversationsView } from "@/app/(hermes)/_dashboard/recent-conversations-view";
import { RecentRecipesView } from "@/app/(hestia)/_dashboard/recent-recipes-view";
import { ShoppingListView } from "@/app/(hestia)/_dashboard/shopping-list-view";
import { PlutusDashboardViews } from "@/app/(plutus)/_dashboard/plutus-dashboard-views";

export function HomeDashboard() {
  return (
    <div className="grid grid-cols-1 gap-4 md:grid-cols-2 xl:grid-cols-3">
      <PlutusDashboardViews />
      <RecentConversationsView />
      <RecentRecipesView />
      <ShoppingListView />
    </div>
  );
}
