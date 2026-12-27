"use client";

import { type Position } from "@/app/(plutus)/_api/plutus";
import { ClosePositionDialog } from "../../_components/positions/close-position-dialog";
import { CreatePositionDialog } from "../../_components/positions/create-position-dialog";
import { EditPositionDialog } from "../../_components/positions/edit-position-dialog";
import { LinkPositionDialog } from "../../_components/positions/link-position-dialog";
import {
  type SellDraft,
  sellDraftForBuy,
} from "../../_components/positions/position-defaults";

type PositionActionDialogsProps = {
  marketId: string;
  sellDraft: SellDraft | null;
  editPosition: Position | null;
  closePosition: Position | null;
  linkSellPosition: Position | null;
  setSellDraft: (draft: SellDraft | null) => void;
  setEditPosition: (position: Position | null) => void;
  setClosePosition: (position: Position | null) => void;
  setLinkSellPosition: (position: Position | null) => void;
  onChanged: () => void;
};

/** Dialogs opened from the row actions of the portfolio tables. */
export function PositionActionDialogs({
  marketId,
  sellDraft,
  editPosition,
  closePosition,
  linkSellPosition,
  setSellDraft,
  setEditPosition,
  setClosePosition,
  setLinkSellPosition,
  onChanged,
}: PositionActionDialogsProps) {
  return (
    <>
      {sellDraft && (
        <CreatePositionDialog
          marketId={marketId}
          open={!!sellDraft}
          onOpenChange={(v) => {
            if (!v) {
              setSellDraft(null);
              onChanged();
            }
          }}
          linkedBuyPositionId={sellDraft.buyPositionId}
          defaultSymbolId={sellDraft.symbolId}
          defaultSymbolName={sellDraft.symbolName}
          defaults={sellDraft.defaults}
        />
      )}

      {editPosition && (
        <EditPositionDialog
          position={editPosition}
          open={!!editPosition}
          onOpenChange={(v) => {
            if (!v) {
              setEditPosition(null);
              onChanged();
            }
          }}
        />
      )}

      {closePosition && (
        <ClosePositionDialog
          position={closePosition}
          open={!!closePosition}
          onOpenChange={(v) => {
            if (!v) {
              setClosePosition(null);
              onChanged();
            }
          }}
          onClosed={() => {
            onChanged();
            if (closePosition.side === "Buy") {
              setSellDraft(sellDraftForBuy(closePosition));
            }
          }}
        />
      )}

      {linkSellPosition && (
        <LinkPositionDialog
          sellPosition={linkSellPosition}
          marketId={marketId}
          open={!!linkSellPosition}
          onOpenChange={(v) => {
            if (!v) {
              setLinkSellPosition(null);
              onChanged();
            }
          }}
        />
      )}
    </>
  );
}
