"use client";

import { useQuery } from "@tanstack/react-query";
import { useRouter } from "next/navigation";
import { useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { PictureField } from "@/components/picture-field";
import { QueryState } from "@/components/query-state";
import { SkinField } from "@/components/skin-field";
import { Dialog, Field, Input, Textarea, toast } from "@/components/ui";
import { type Company, organisationApi } from "@/lib/api/settings/organisation";
import { msg } from "@/lib/i18n/msg";

const queryKey = ["iam", "company"];
const logoLimit = 200_000; // CompanyDetails.MaxLogo

/** What documents print about the company besides its name. */
export function CompanyDialog({ onClose }: { onClose: () => void }) {
  const company = useQuery({ queryKey, queryFn: organisationApi.company, gcTime: 0 });
  return company.data ? (
    <CompanyForm company={company.data} onClose={onClose} />
  ) : (
    <Dialog open onOpenChange={(open) => !open && onClose()} title={msg("org.papers")}>
      <QueryState query={company}>{() => null}</QueryState>
    </Dialog>
  );
}

const texts = ["phone", "email", "website", "taxPin"] as const;

function CompanyForm({ company, onClose }: { company: Company; onClose: () => void }) {
  const [form, setForm] = useState({
    address: company.address ?? "",
    phone: company.phone ?? "",
    email: company.email ?? "",
    website: company.website ?? "",
    taxPin: company.taxPin ?? "",
    paymentDetails: company.paymentDetails ?? "",
    logo: company.logo ?? null,
    colour: company.colour ?? "",
  });
  const router = useRouter();
  const set = (change: Partial<typeof form>) => setForm((f) => ({ ...f, ...change }));
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg("org.papers")}
      description={msg("org.papersIntro", { name: company.name ?? "" })}
      submitLabel={msg("org.savePapers")}
      action={() => organisationApi.setCompany(form)}
      refresh={[queryKey]}
      onDone={() => {
        toast.success(msg("party.saved", { name: company.name ?? "" }));
        router.refresh(); // the menu, the tab and the colours come from the server
      }}
    >
      <PictureField
        label={msg("org.logo")}
        hint={msg("org.logoHint")}
        value={form.logo}
        limit={logoLimit}
        onChange={(logo) => set({ logo })}
      />
      <SkinField
        label={msg("org.colour")}
        hint={msg("org.colourHint")}
        value={form.colour}
        onChange={(colour) => set({ colour })}
      />
      <Field label={msg("org.address")} hint={msg("org.addressHint")}>
        <Textarea
          rows={3}
          maxLength={300}
          value={form.address}
          onChange={(e) => set({ address: e.target.value })}
        />
      </Field>
      {texts.map((name) => (
        <Field key={name} label={msg(`org.${name}`)} hint={name === "taxPin" && msg("org.taxPinHint")}>
          <Input
            type={name === "email" ? "email" : "text"}
            maxLength={{ phone: 50, email: 100, website: 100, taxPin: 20 }[name]}
            value={form[name]}
            onChange={(e) =>
              set({ [name]: name === "taxPin" ? e.target.value.toUpperCase() : e.target.value })
            }
          />
        </Field>
      ))}
      <Field label={msg("org.paymentDetails")} hint={msg("org.paymentDetailsHint")}>
        <Textarea
          rows={3}
          maxLength={500}
          value={form.paymentDetails}
          onChange={(e) => set({ paymentDetails: e.target.value })}
        />
      </Field>
    </ActionDialog>
  );
}
