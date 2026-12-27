"use client";

import AutosizeTextarea from "@/components/shared/autosize-textarea";
import { ConfirmationButton } from "@/components/shared/confirmation-button";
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
        <Input
          type="number"
          readOnly={isReadOnly}
          value={model.temperature?.toFixed(2) ?? 0.7}
          step={0.01}
          onChange={(e: ChangeEvent<HTMLInputElement>) => {
            const temperature = parseFloat(e.target.value);
            if (!isNaN(temperature)) {
              setModel((prev) => ({ ...prev, temperature }));
            }
          }}
          className="w-full"
        />
      </div>

      <div className="grid grid-cols-1 md:grid-cols-2 gap-4 mt-4">
        <Typography variant="h4">Max Tokens</Typography>
        <Input
          type="number"
          readOnly={isReadOnly}
          value={model.maxTokens ?? 128}
          step={1}
          onChange={(e: ChangeEvent<HTMLInputElement>) => {
            const maxTokens = parseInt(e.target.value);
            if (!isNaN(maxTokens)) {
              setModel((prev) => ({ ...prev, maxTokens }));
            }
          }}
          className="w-full"
        />
      </div>

      <div className="grid grid-cols-1 md:grid-cols-2 gap-4 mt-4">
        <Typography variant="h4">Context Window</Typography>
        <Input
          type="number"
          readOnly={isReadOnly}
          value={model.contextWindow ?? ""}
          step={1}
          placeholder="e.g. 128000"
          onChange={(e: ChangeEvent<HTMLInputElement>) => {
            const contextWindow = parseInt(e.target.value);
            setModel((prev) => ({
              ...prev,
              contextWindow: isNaN(contextWindow) ? null : contextWindow,
            }));
          }}
          className="w-full"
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
