import { msg } from "@/lib/i18n/msg";
import { Combobox, Input } from "./ui";

/** A code and its name, from a module's "choices" (for people who may not open the list it comes from). */
interface Choice {
  code: string;
  name: string;
}

/** One of the names the backend offers. */
export function ChoiceSelect({
  options,
  placeholder,
  codeFirst,
  ...props
}: {
  /** Undefined while loading. */
  options: Choice[] | undefined;
  placeholder: string;
  /** Accounts are known by their number: "4700 Project income". */
  codeFirst?: boolean;
  value: string;
  onChange: (code: string) => void;
  disabled?: boolean;
}) {
  return (
    <Combobox
      options={(options ?? []).map((o) =>
        codeFirst
          ? { value: o.code, label: `${o.code} ${o.name}` }
          : { value: o.code, label: o.name, hint: o.code },
      )}
      placeholder={options ? placeholder : msg("common.loading")}
      {...props}
    />
  );
}

/** A user of the system. Typed when they sign in elsewhere (an outside provider) and we have no list. */
export function PersonSelect({
  people,
  value,
  onChange,
}: {
  people: Choice[] | undefined;
  value: string;
  onChange: (userName: string) => void;
}) {
  if (people?.length === 0) {
    return <Input value={value} maxLength={100} onChange={(e) => onChange(e.target.value)} />;
  }
  // Someone who has left stays visible until somebody else is chosen.
  const known = !value || people?.some((p) => p.code === value);
  return (
    <ChoiceSelect
      options={known ? people : people && [...people, { code: value, name: value }]}
      placeholder={msg("person.pick")}
      value={value}
      onChange={onChange}
    />
  );
}
