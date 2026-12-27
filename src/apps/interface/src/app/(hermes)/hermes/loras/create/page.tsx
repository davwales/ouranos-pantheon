"use client";

import { Typography } from "@/components/shared/typography";
import { LoraForm } from "@/app/(hermes)/_components/lora-form";
import { type LoraFormInput } from "@/app/(hermes)/_lib/types";
import { hermesApi } from "@/app/(hermes)/_api/hermes";
import { useRouter } from "next/navigation";
import { useState } from "react";
import { PublicModeGate } from "@/app/(hermes)/_components/public-mode-gate";

export default function CreateLoraPage() {
  const router = useRouter();
  const [loading, setLoading] = useState(false);

  const handleSave = async (input: LoraFormInput) => {
    setLoading(true);
    try {
      await hermesApi.createLora({
        name: input.name,
        identifier: input.identifier,
        weight: input.weight,
        isPublic: input.isPublic,
        triggerPhrase: input.triggerPhrase?.trim() || null,
      });
      router.push("/hermes/loras");
    } catch (err) {
      console.error(err);
    } finally {
      setLoading(false);
    }
  };

  return (
    <PublicModeGate backHref="/hermes/loras" backLabel="Back to LoRAs">
      <div className="m-4">
        <Typography variant="h2" className="border-b-0">
          Register LoRA
        </Typography>

        <LoraForm onSave={handleSave} loading={loading} />
      </div>
    </PublicModeGate>
  );
}
