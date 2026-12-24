"use client";

import { useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { toastSaved } from "@/components/journal-records";
import { ProblemMessage } from "@/components/problem-message";
import {
  Alert,
  Button,
  Card,
  CardBody,
  CardFooter,
  Combobox,
  Field,
  Input,
  PageHeader,
  TextLink,
} from "@/components/ui";
import { useSubmit } from "@/components/use-submit";
import { ScreenLink, useScreenTab, useWorkspace } from "@/components/workspace/workspace";
import { assetsApi } from "@/lib/api/fa/assets";
import { msg } from "@/lib/i18n/msg";
import { methodText, paths, refresh, useCategories } from "./shared";
import { blankTerms, TermsFields, termsComplete, toTerms } from "./terms";

const blank = () => ({ categoryCode: "", name: "", description: "", location: "", serialNumber: "" });

export default function NewAssetScreen() {
  const [details, setDetails] = useState(blank);
  const [terms, setTerms] = useState(() => blankTerms());
  const { data: categories } = useCategories();
  const { busy, problem, run } = useSubmit();
  const { setUnsaved } = useScreenTab();
  const { open } = useWorkspace();
  const queries = useQueryClient();
  const set = (patch: Partial<typeof details>) => setDetails((d) => ({ ...d, ...patch }));
  const category = categories?.find((c) => c.code === details.categoryCode);

  const save = run(async () => {
    const saved = await assetsApi.createAsset({
      categoryCode: details.categoryCode,
      name: details.name.trim(),
      description: details.description.trim() || null,
      location: details.location.trim() || null,
      serialNumber: details.serialNumber.trim() || null,
      terms: toTerms(terms),
    });
    toastSaved(saved);
    setDetails(blank());
    setTerms(blankTerms());
    setUnsaved(false);
    for (const queryKey of refresh) queries.invalidateQueries({ queryKey });
    queries.setQueryData(["fa", "asset", saved.id], saved); // its tab shows it at once
    open(`${paths.assets}/${saved.id}`);
  });

  return (
    <>
      <PageHeader title={msg("asset.new")} description={msg("asset.newIntro")} />
      <Card>
        <form onSubmit={save}>
          <CardBody className="space-y-6">
            {categories?.length === 0 && (
              <Alert tone="info" title={msg("asset.noCategories")}>
                <TextLink asChild>
                  <ScreenLink href={paths.categories}>{msg("asset.addCategory")}</ScreenLink>
                </TextLink>
              </Alert>
            )}
            <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
              <Field label={msg("asset.category")} required hint={category && methodText(category)}>
                <Combobox
                  options={(categories ?? [])
                    .filter((c) => c.isActive)
                    .map((c) => ({ value: c.code, label: c.name, hint: c.code }))}
                  placeholder={msg(categories ? "asset.pickCategory" : "common.loading")}
                  value={details.categoryCode}
                  onChange={(categoryCode) => set({ categoryCode })}
                />
              </Field>
              <Field label={msg("ledger.col.name")} required>
                <Input value={details.name} maxLength={200} onChange={(e) => set({ name: e.target.value })} />
              </Field>
              <Field label={msg("asset.serial")}>
                <Input
                  value={details.serialNumber}
                  maxLength={100}
                  onChange={(e) => set({ serialNumber: e.target.value })}
                />
              </Field>
              <Field label={msg("asset.location")} hint={msg("asset.locationHint")}>
                <Input
                  value={details.location}
                  maxLength={100}
                  onChange={(e) => set({ location: e.target.value })}
                />
              </Field>
              <Field label={msg("asset.description")} className="lg:col-span-2">
                <Input
                  value={details.description}
                  maxLength={500}
                  onChange={(e) => set({ description: e.target.value })}
                />
              </Field>
              <TermsFields value={terms} onChange={(patch) => setTerms((t) => ({ ...t, ...patch }))} />
            </div>
            <ProblemMessage problem={problem} />
          </CardBody>
          <CardFooter>
            <Button type="submit" loading={busy} disabled={!details.categoryCode || !termsComplete(terms)}>
              {msg("asset.save")}
            </Button>
          </CardFooter>
        </form>
      </Card>
    </>
  );
}
