"use client";

import { useQuery } from "@tanstack/react-query";
import { type ReactNode, useState } from "react";
import { ProblemMessage } from "@/components/problem-message";
import { QueryState } from "@/components/query-state";
import {
  Alert,
  Button,
  Card,
  CardBody,
  CardFooter,
  Checkbox,
  Field,
  Input,
  Select,
  Steps,
  toast,
} from "@/components/ui";
import { useSubmit } from "@/components/use-submit";
import { useScreenTab } from "@/components/workspace/workspace";
import {
  type Client,
  type ClientOptions,
  type ClientSetup,
  type ClientStage,
  clientsApi,
} from "@/lib/api/clients/clients";
import { msg } from "@/lib/i18n/msg";
import { moduleName } from "@/lib/screens";
import { CheckStep, Choice, Long, ModuleTicks, OnOff, SetupContext, Text, Whole } from "./fields";
import { usual } from "./modules";
import { monthName, type SetupField, type StepId, stepOf, steps } from "./shared";

const start: ClientSetup = {
  legalName: null,
  taxPin: null,
  industry: null,
  country: "KE",
  contactName: null,
  contactPhone: null,
  contactEmail: null,
  stack: null,
  hosting: null,
  webAddress: null,
  goLive: null,
  modules: [],
  currency: "KES",
  timeZone: "Africa/Nairobi",
  yearStartMonth: 1,
  branches: false,
  approvalsRequired: true,
  noApprovalIn: [],
  passwordMinLength: null,
  passwordExpiryDays: null,
  idleTimeoutMinutes: null,
  mailHost: null,
  mailFrom: null,
  etims: false,
  mobileMoney: false,
  coreBankingName: null,
  otherSystems: null,
  oldSystem: null,
  oldSystemName: null,
  dataToMove: null,
  remarks: null,
};

interface ClientFormProps {
  /** Leave out for a new one. */
  client?: Client;
  onSaved: (client: Client) => void;
  onCancel?: () => void;
}

export function ClientForm(props: ClientFormProps) {
  const options = useQuery({ queryKey: ["clients", "options"], queryFn: clientsApi.options });
  return <QueryState query={options}>{(o) => <Form {...props} options={o} />}</QueryState>;
}

const order = [...(Object.keys(steps) as StepId[]), "check"] as const;

function Form({ client, onSaved, onCancel, options }: ClientFormProps & { options: ClientOptions }) {
  const [step, setStep] = useState<string>(order[0]);
  const [code, setCode] = useState("");
  const [name, setName] = useState(client?.name ?? "");
  const [stage, setStage] = useState<ClientStage>(client?.stage ?? "Preparing");
  const [note, setNote] = useState("");
  const [setup, setSetup] = useState<ClientSetup>(client?.setup ?? start);
  const { busy, problem, run } = useSubmit();
  const { setUnsaved } = useScreenTab();
  const set = (values: Partial<ClientSetup>) => {
    setUnsaved(true);
    setSetup((s) => ({ ...s, ...values }));
  };

  const save = run(async () => {
    const saved = client
      ? await clientsApi.change(client.id, {
          name,
          stage,
          version: client.version,
          setup,
          note: note.trim() || null,
        })
      : await clientsApi.create({ code, name, setup });
    toast.success(msg("party.saved", { name: saved.name }));
    setUnsaved(false);
    onSaved(saved);
  });

  const missing = missingOf(setup, options);
  const at = order.indexOf(step as (typeof order)[number]);
  const fields: Record<StepId, ReactNode> = {
    company: (
      <>
        <Field label={msg("client.name")} required>
          <Input value={name} maxLength={200} onChange={(e) => setName(e.target.value)} />
        </Field>
        {!client && (
          <Field label={msg("client.code")} required hint={msg("client.codeHint")}>
            <Input value={code} maxLength={20} onChange={(e) => setCode(e.target.value.toUpperCase())} />
          </Field>
        )}
        <Text of="legalName" />
        <Choice
          of="industry"
          values={Object.keys(usual)}
          onPick={(kind) =>
            // Only a suggestion, and only while nothing was chosen.
            setup.modules.length === 0 && set({ modules: usual[kind] ?? [] })
          }
        />
        <Text of="country" hint="client.h.country" maxLength={2} className="max-w-24" />
        <Text of="taxPin" hint="client.h.taxPin" />
        <Text of="contactName" />
        <Text of="contactPhone" hint="client.h.contactPhone" />
        <Text of="contactEmail" type="email" />
      </>
    ),
    installation: (
      <>
        <Choice of="stack" values={["DotNet", "Java"]} hint="client.h.stack" />
        <Choice of="hosting" values={["Ours", "Theirs"]} />
        <Text of="webAddress" hint="client.h.webAddress" type="url" />
        <Text of="goLive" type="date" className="max-w-44" />
      </>
    ),
    modules: <ModuleTicks setup={setup} options={options} set={set} />,
    money: (
      <>
        <Text of="currency" maxLength={3} className="max-w-24" />
        <Choice of="timeZone" values={options.timeZones} />
        <Field label={msg("client.f.yearStartMonth")}>
          <Select
            value={setup.yearStartMonth ?? ""}
            onChange={(e) => set({ yearStartMonth: Number(e.target.value) || null })}
          >
            <option value="" />
            {Array.from({ length: 12 }, (_, i) => i + 1).map((m) => (
              <option key={m} value={m}>
                {monthName(m)}
              </option>
            ))}
          </Select>
        </Field>
        <OnOff of="branches" />
      </>
    ),
    rules: (
      <>
        <div className="sm:col-span-2">
          <OnOff of="approvalsRequired" />
        </div>
        {setup.approvalsRequired && setup.modules.length > 0 && (
          <fieldset className="space-y-2 sm:col-span-2">
            <legend className="mb-2 font-medium text-sm">{msg("client.f.noApprovalIn")}</legend>
            {setup.modules.map((m) => (
              <Checkbox
                key={m}
                label={moduleName(m)}
                checked={setup.noApprovalIn.includes(m)}
                onCheckedChange={(on) =>
                  set({
                    noApprovalIn: on ? [...setup.noApprovalIn, m] : setup.noApprovalIn.filter((x) => x !== m),
                  })
                }
              />
            ))}
          </fieldset>
        )}
        <Whole of="passwordMinLength" min={8} max={64} hint="client.h.password" />
        <Whole of="passwordExpiryDays" min={0} max={730} hint="client.h.expiry" />
        <Whole of="idleTimeoutMinutes" min={1} max={480} hint="client.h.password" />
      </>
    ),
    systems: (
      <>
        <Text of="mailHost" hint="client.h.mailHost" />
        <Text of="mailFrom" type="email" />
        <OnOff of="etims" hint="client.h.etims" />
        <OnOff of="mobileMoney" hint="client.h.mobileMoney" />
        {setup.modules.includes("bnk") && <Text of="coreBankingName" />}
        <Long of="otherSystems" hint="client.h.otherSystems" />
      </>
    ),
    data: (
      <>
        <Choice
          of="oldSystem"
          values={["Nothing", "Excel", "AnotherErp", "OwnDatabase", "CoreBanking", "Paper"]}
        />
        {setup.oldSystem && setup.oldSystem !== "Nothing" && (
          <>
            <Text of="oldSystemName" />
            {setup.oldSystem === "CoreBanking" && (
              <Alert className="sm:col-span-2">{msg("client.coreNote")}</Alert>
            )}
            <Long of="dataToMove" hint="client.h.dataToMove" />
          </>
        )}
        <Long of="remarks" hint="client.h.remarks" />
      </>
    ),
  };

  return (
    <SetupContext value={{ setup, set }}>
      <form onSubmit={save} noValidate>
        <Steps
          current={step}
          onChange={setStep}
          steps={order.map((id) => ({
            id,
            label: msg(`client.step.${id}`),
            done: id !== "check" && missing.every((m) => stepOf(m) !== id) && (id !== "company" || !!name),
            content: (
              <Card>
                <CardBody className="grid items-start gap-4 sm:grid-cols-2">
                  {id === "check" ? (
                    <CheckStep missing={missing} onGo={setStep}>
                      {client && (
                        <>
                          <Field label={msg("client.stage")} hint={msg("client.stageHint")}>
                            <Select value={stage} onChange={(e) => setStage(e.target.value as ClientStage)}>
                              {(["Preparing", "Ready", "Live", "Ended"] as const).map((s) => (
                                <option key={s} value={s}>
                                  {msg(`client.stage.${s}`)}
                                </option>
                              ))}
                            </Select>
                          </Field>
                          <Field label={msg("client.note")}>
                            <Input value={note} maxLength={500} onChange={(e) => setNote(e.target.value)} />
                          </Field>
                        </>
                      )}
                    </CheckStep>
                  ) : (
                    fields[id]
                  )}
                  <div className="empty:hidden sm:col-span-2">
                    <ProblemMessage problem={problem} />
                  </div>
                </CardBody>
                <CardFooter>
                  {onCancel && (
                    <Button
                      variant="ghost"
                      onClick={() => {
                        setUnsaved(false);
                        onCancel();
                      }}
                    >
                      {msg("common.cancel")}
                    </Button>
                  )}
                  {at > 0 && (
                    <Button variant="secondary" onClick={() => setStep(order[at - 1] ?? step)}>
                      {msg("common.back")}
                    </Button>
                  )}
                  <Button
                    type="submit"
                    loading={busy}
                    disabled={!name.trim() || (!client && code.length < 2)}
                    variant={id === "check" ? "primary" : "secondary"}
                  >
                    {msg(id === "check" ? "common.save" : "client.saveLater")}
                  </Button>
                  {id !== "check" && (
                    <Button onClick={() => setStep(order[at + 1] ?? step)}>{msg("common.next")}</Button>
                  )}
                </CardFooter>
              </Card>
            ),
          }))}
        />
      </form>
    </SetupContext>
  );
}

/** Shown while filling in; the backend decides when a client becomes Ready. */
function missingOf(s: ClientSetup, { modules }: ClientOptions): string[] {
  const needed: SetupField[] = [
    "legalName",
    "country",
    "contactName",
    "stack",
    "hosting",
    "webAddress",
    "currency",
    "timeZone",
    "yearStartMonth",
    "oldSystem",
  ];
  const lacks = modules
    .filter((m) => s.modules.includes(m.code))
    .flatMap((m) => m.needs.filter((n) => !s.modules.includes(n)).map((n) => `needs:${m.code}:${n}`));
  return [
    ...needed.filter((f) => !s[f]),
    ...(s.contactPhone || s.contactEmail ? [] : ["contactPhone"]),
    ...(s.modules.length > 0 ? [] : ["modules"]),
    ...lacks,
  ];
}
