import { hermesApi } from "@/app/(hermes)/_api/hermes";
import { ModelForm } from "@/app/(hermes)/_components/model-form";
import type { ModelFormInput } from "@/app/(hermes)/_lib/types";
import { fireEvent, render, screen } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";

vi.mock("@/app/(hermes)/_api/hermes", () => ({
  hermesApi: { getAvailableModels: vi.fn(), getAllToolSets: vi.fn() },
}));

const model: ModelFormInput = {
  name: "Test model",
  modelIdentifier: "test/model",
  systemPrompt: "",
  temperature: 0.7,
  maxTokens: 2048,
  defaultToolSetId: null,
  contextWindow: 128000,
  isDefault: false,
  isPublic: true,
};

function type(label: string, ...values: string[]) {
  const input = screen.getByRole("textbox", { name: label });
  fireEvent.focus(input);
  for (const value of values) {
    fireEvent.change(input, { target: { value } });
  }
  return input;
}

function submit() {
  fireEvent.click(screen.getByRole("button", { name: "Save" }));
}

describe("ModelForm", () => {
  beforeEach(() => {
    vi.mocked(hermesApi.getAvailableModels).mockResolvedValue([]);
    vi.mocked(hermesApi.getAllToolSets).mockResolvedValue([]);
  });

  it("keeps the temperature as it is typed", async () => {
    const onSave = vi.fn();
    render(<ModelForm initial={model} onSave={onSave} />);
    await screen.findByDisplayValue("Test model");

    const input = type("Temperature", "1", "1.", "1.2", "1.25");
    expect(input).toHaveValue("1.25");
    submit();

    expect(onSave).toHaveBeenCalledWith({ ...model, temperature: 1.25 });
  });

  it.each([
    { label: "Temperature", field: "temperature" },
    { label: "Max tokens", field: "maxTokens" },
    { label: "Context window", field: "contextWindow" },
  ])("saves a cleared $label as unset", async ({ label, field }) => {
    const onSave = vi.fn();
    render(<ModelForm initial={model} onSave={onSave} />);
    await screen.findByDisplayValue("Test model");

    type(label, "");
    submit();

    expect(onSave).toHaveBeenCalledWith({ ...model, [field]: null });
  });

  it("shows what chats use when a value is unset", async () => {
    render(<ModelForm initial={{ ...model, temperature: null, maxTokens: null }} onSave={vi.fn()} />);
    await screen.findByDisplayValue("Test model");

    expect(screen.getByRole("textbox", { name: "Temperature" })).toHaveValue("");
    const maxTokens = screen.getByRole("textbox", { name: "Max tokens" });
    expect(maxTokens).toHaveValue("");
    expect(maxTokens).toHaveAttribute("placeholder", "8,192 (default)");
  });
});
