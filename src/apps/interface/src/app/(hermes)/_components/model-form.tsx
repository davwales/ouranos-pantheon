"use client";

import AutosizeTextarea from "@/components/shared/autosize-textarea";
import { ConfirmationButton } from "@/components/shared/confirmation-button";
import { NumericInput } from "@/components/shared/numeric-input";
import { Typography } from "@/components/shared/typography";
import { hermesApi } from "@/app/(hermes)/_api/hermes";
import { ModelFormInput } from "@/app/(hermes)/_lib/types";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from "@/components/ui/select";
import { Separator } from "@/components/ui/separator";
import { useApi } from "@/hooks/use-api";
import React, { ChangeEvent, useMemo, useState } from "react";
import { ToolSetSelect } from "@/app/(hermes)/_components/tool-set-select";
import { useUnsavedChangesGuard } from "@/hooks/use-unsaved-changes-guard";
import { hasChanges } from "@/lib/has-changes";

/** Mirrors `ModelDefaults.MaxTokens` in the backend, which chats use when a model has no value. */
const DEFAULT_MAX_TOKENS = 8192;

function toWholeNumber(value: number | null): number | null {
  return value === null ? null : Math.trunc(value);
}

export function ModelForm({
  onSave,
  onDelete,
  submitText,
  initial,
  loading,
  ...props
}: React.ComponentProps<"form"> & {
  onSave?: (input: ModelFormInput) => void;
  submitText?: string;
  onDelete?: () => void;
  initial?: ModelFormInput;
  loading?: boolean;
}) {
  const [baseline] = useState<ModelFormInput>(
    () =>
      initial || {
        name: "",
        modelIdentifier: "",
        systemPrompt: "",
        temperature: null,
        maxTokens: null,
        defaultToolSetId: null,
        contextWindow: null,
        isDefault: false,
        isPublic: true,
      },
  );
  const [model, setModel] = useState<ModelFormInput>(baseline);
  useUnsavedChangesGuard(hasChanges(model, baseline));
  const [availableModelsState] = useApi(() => hermesApi.getAvailableModels());
  const [toolSetsState] = useApi(() => hermesApi.getAllToolSets());

  const modelOptions = useMemo(() => {
    const models = availableModelsState.data ?? [];
    models.sort((a, b) =>
      a.modelIdentifier.localeCompare(b.modelIdentifier),
    );
    return models;
  }, [availableModelsState.data]);

  const handleSubmit = (event: React.FormEvent) => {
    event.preventDefault();
    if (onSave) {
      onSave(model);
    }
  };

  const isReadOnly = useMemo(() => !Boolean(onSave), [onSave]);

  return (
    <form {...props} onSubmit={handleSubmit}>
      <div className="grid grid-cols-1 md:grid-cols-2 gap-4 mt-4">
        <Typography variant="h4">Name</Typography>
        <Input
          type="text"
          readOnly={isReadOnly}
          value={model.name}
          onChange={(e: ChangeEvent<HTMLInputElement>) =>
            setModel((prev) => ({ ...prev, name: e.target.value }))
          }
          className="w-full"
        />
      </div>

      <div className="grid grid-cols-1 md:grid-cols-2 gap-4 mt-4">
        <Typography variant="h4">Model Identifier</Typography>
        <Select
          value={model.modelIdentifier}
          onValueChange={(value) =>
            setModel((prev) => ({ ...prev, modelIdentifier: value }))
          }
          disabled={isReadOnly}
        >
          <SelectTrigger className="w-full">
            <SelectValue placeholder="Select a model" />
          </SelectTrigger>
          <SelectContent>
            {modelOptions.map((m) => (
              <SelectItem key={m.modelIdentifier} value={m.modelIdentifier}>
                {m.modelIdentifier}
                {m.ownedBy ? ` (${m.ownedBy})` : ""}
              </SelectItem>
            ))}
          </SelectContent>
        </Select>
      </div>

      <div className="grid grid-cols-1 md:grid-cols-2 gap-4 mt-4">
        <Typography variant="h4">System Prompt</Typography>
        <AutosizeTextarea
          value={model.systemPrompt}
          onChange={(e: ChangeEvent<HTMLTextAreaElement>) =>
            setModel((prev) => ({ ...prev, systemPrompt: e.target.value }))
          }
          placeholder="Base system-level instructions..."
          disabled={isReadOnly}
          className="w-full"
        />
      </div>

      <div className="grid grid-cols-1 md:grid-cols-2 gap-4 mt-4">
        <Typography variant="h4">Temperature</Typography>
        <NumericInput
          aria-label="Temperature"
          value={model.temperature}
          min={0}
          step={0.01}
          placeholder="Model default"
          disabled={isReadOnly}
          onChange={(temperature) =>
            setModel((prev) => ({ ...prev, temperature }))
          }
        />
      </div>

      <div className="grid grid-cols-1 md:grid-cols-2 gap-4 mt-4">
        <Typography variant="h4">Max Tokens</Typography>
        <NumericInput
          aria-label="Max tokens"
          value={model.maxTokens}
          min={1}
          step={1}
          placeholder={`${DEFAULT_MAX_TOKENS.toLocaleString("en-US")} (default)`}
          disabled={isReadOnly}
          onChange={(value) =>
            setModel((prev) => ({ ...prev, maxTokens: toWholeNumber(value) }))
          }
        />
      </div>

      <div className="grid grid-cols-1 md:grid-cols-2 gap-4 mt-4">
        <Typography variant="h4">Context Window</Typography>
        <NumericInput
          aria-label="Context window"
          value={model.contextWindow}
          min={1}
          step={1}
          placeholder="e.g. 128,000"
          disabled={isReadOnly}
          onChange={(value) =>
            setModel((prev) => ({
              ...prev,
              contextWindow: toWholeNumber(value),
            }))
          }
        />
      </div>

      <div className="grid grid-cols-1 md:grid-cols-2 gap-4 mt-4 items-center">
        <div>
          <Typography variant="h4">Default Tool Set</Typography>
          <Typography variant="muted">
            Preselected for new conversations; can be changed per conversation.
          </Typography>
        </div>
        <ToolSetSelect
          value={model.defaultToolSetId}
          toolSets={toolSetsState.data ?? []}
          disabled={isReadOnly}
          aria-label="Default tool set"
          onChange={(defaultToolSetId) =>
            setModel((prev) => ({ ...prev, defaultToolSetId }))
          }
          className="w-full"
        />
      </div>

      <div className="grid grid-cols-1 md:grid-cols-2 gap-4 mt-4 items-center">
        <Typography variant="h4">Default</Typography>
        <input
          type="checkbox"
          checked={model.isDefault}
          disabled={isReadOnly}
          onChange={(e: ChangeEvent<HTMLInputElement>) =>
            setModel((prev) => ({ ...prev, isDefault: e.target.checked }))
          }
          className="h-5 w-5 cursor-pointer"
        />
      </div>

      <div className="grid grid-cols-1 md:grid-cols-2 gap-4 mt-4 items-center">
        <Typography variant="h4">Public</Typography>
        <input
          type="checkbox"
          checked={model.isPublic}
          disabled={isReadOnly}
          onChange={(e: ChangeEvent<HTMLInputElement>) =>
            setModel((prev) => ({ ...prev, isPublic: e.target.checked }))
          }
          className="h-5 w-5 cursor-pointer"
        />
      </div>

      {!isReadOnly && (
        <div>
          <Separator className="my-4" />

          {(onSave || onDelete) && (
            <div className="grid grid-cols-1 gap-4 md:flex md:justify-between">
              {onSave && (
                <Button type="submit" className="w-full md:w-40">
                  {submitText ?? "Save"}
                </Button>
              )}
              {onDelete && (
                <ConfirmationButton
                  title="Delete Model"
                  description="Are you sure you want to delete this model? This action cannot be undone."
                  onConfirm={onDelete}
                  disabled={loading}
                  variant="destructive"
                  type="button"
                  className="w-full md:w-40"
                >
                  Delete Model
                </ConfirmationButton>
              )}
            </div>
          )}
        </div>
      )}
    </form>
  );
}
