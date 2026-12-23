"use client";

import { Search } from "lucide-react";
import { useEffect, useRef, useState } from "react";
import { cn } from "@/lib/cn";
import { msg } from "@/lib/i18n/msg";
import { Input } from "./field";

interface SearchInputProps {
  /** For screen readers: what is searched. */
  label: string;
  placeholder?: string;
  value: string;
  onChange: (value: string) => void;
  /** Milliseconds to wait until the user stops typing. For searches the server answers; 0 reacts to every key. */
  delay?: number;
  className?: string;
}

export function SearchInput({ label, placeholder, value, onChange, delay = 0, className }: SearchInputProps) {
  const [typed, setTyped] = useState(value);
  const [seen, setSeen] = useState(value);
  const timer = useRef<ReturnType<typeof setTimeout>>(undefined);
  if (value !== seen) {
    setSeen(value);
    setTyped(value); // cleared or set from outside
  }
  useEffect(() => () => clearTimeout(timer.current), []);
  const change = (next: string) => {
    setTyped(next);
    clearTimeout(timer.current);
    if (delay === 0) onChange(next);
    else timer.current = setTimeout(() => onChange(next), delay);
  };
  return (
    <div className={cn("relative sm:w-72", className)}>
      <Search
        className="pointer-events-none absolute top-1/2 left-3 size-4 -translate-y-1/2 text-muted"
        aria-hidden
      />
      <Input
        type="search"
        value={typed}
        onChange={(e) => change(e.target.value)}
        placeholder={placeholder ?? msg("common.search")}
        aria-label={`${msg("common.search")}: ${label}`}
        className="pl-9"
      />
    </div>
  );
}
