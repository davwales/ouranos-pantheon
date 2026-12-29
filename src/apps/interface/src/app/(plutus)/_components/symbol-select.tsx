"use client";

import { Command, CommandItem, CommandList } from "@/components/ui/command";
import { Input } from "@/components/ui/input";
import { useApi } from "@/hooks/use-api";
import { useDebounce } from "@/hooks/use-debounce";
import { type Symbol, plutusApi } from "@/app/(plutus)/_api/plutus";
import { Command as CommandPrimitive } from "cmdk";
import { useMemo, useState } from "react";

export type SelectedSymbol = {
  id: string;
  name: string;
};

export function SymbolSelect({
  marketId,
  value,
  onChange,
}: {
  marketId: string;
  value: SelectedSymbol | null;
  onChange: (symbol: SelectedSymbol | null) => void;
}) {
  const [search, setSearch] = useState("");
  const [isFocused, setIsFocused] = useState(false);
  const [isOpen, setIsOpen] = useState(false);
  const debouncedSearch = useDebounce(search);

  const take = 10;

  const filter = useMemo(
    () => [
      `marketId:eq:${marketId}`,
      ...(isOpen && debouncedSearch ? [`name:like:${debouncedSearch}`] : []),
    ],
    [marketId, isOpen, debouncedSearch],
  );

  const [state] = useApi(
    () =>
      isOpen
        ? plutusApi.getAllSymbols({ filter, skip: 0, take })
        : Promise.resolve({ items: [] as Symbol[], totalCount: 0, skip: 0, take: 0 }),
    [isOpen, filter, take],
  );

  const handleSearchChange = (next: string) => {
    setSearch(next);
    setIsOpen(true);
    if (value) {
      onChange(null);
    }
  };

  const handleSelect = (symbol: SelectedSymbol) => {
    onChange(symbol);
    setSearch(symbol.name);
    setIsOpen(false);
  };

  const handleFocus = (e: React.FocusEvent<HTMLInputElement>) => {
    setSearch(value?.name ?? "");
    setIsFocused(true);
    setIsOpen(true);
    e.currentTarget.select();
  };

  const handleBlur = () => {
    setIsFocused(false);
    setIsOpen(false);
  };

  const items = state.data?.items ?? [];

  return (
    <Command shouldFilter={false} className="relative overflow-visible bg-transparent">
      <CommandPrimitive.Input
        asChild
        value={isFocused ? search : (value?.name ?? "")}
        onValueChange={handleSearchChange}
      >
        <Input
          placeholder="Search for a symbol"
          onFocus={handleFocus}
          onBlur={handleBlur}
          onClick={() => setIsOpen(true)}
        />
      </CommandPrimitive.Input>
      {isOpen && items.length > 0 && (
        <CommandList
          // Keeps the focus in the field, which closes the list when it loses it.
          onMouseDown={(e) => e.preventDefault()}
          className="absolute top-full z-50 mt-1 w-full max-h-60 rounded-md border bg-card p-1 shadow-lg"
        >
          {items.map((symbol) => (
            <CommandItem
              key={symbol.id}
              value={symbol.id}
              onSelect={() => handleSelect({ id: symbol.id, name: symbol.name })}
            >
              <span className="font-medium">{symbol.name}</span>
              {symbol.subcode && (
                <span className="text-muted-foreground">({symbol.subcode})</span>
              )}
            </CommandItem>
          ))}
        </CommandList>
      )}
    </Command>
  );
}
