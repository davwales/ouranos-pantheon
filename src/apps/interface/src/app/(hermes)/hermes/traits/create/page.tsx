"use client";

import { Typography } from "@/components/shared/typography";
import { TraitForm } from "@/app/(hermes)/_components/trait-form";
import { TraitFormInput } from "@/app/(hermes)/_lib/types";
import { hermesApi } from "@/app/(hermes)/_api/hermes";
import { useRouter } from "next/navigation";
import { useState } from "react";
import { PublicModeGate } from "@/app/(hermes)/_components/public-mode-gate";

export default function CreateTraitPage() {
  const router = useRouter();
  const [loading, setLoading] = useState(false);

  const handleSave = async (input: TraitFormInput) => {
    setLoading(true);
    try {
      await hermesApi.createTrait({
        name: input.name,
        content: input.content,
        isPublic: input.isPublic,
      });
      router.push("/hermes/traits");
    } catch (err) {
      console.error(err);
    } finally {
      setLoading(false);
    }
  };

  return (
    <PublicModeGate backHref="/hermes/traits" backLabel="Back to Traits">
      <div className="m-4">
        <Typography variant="h2" className="border-b-0">
          Create Trait
        </Typography>

        <TraitForm onSave={handleSave} loading={loading} />
      </div>
    </PublicModeGate>
  );
}
