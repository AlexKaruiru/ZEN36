"use client";

import { Command } from "cmdk";
import { Search } from "lucide-react";
import { createContext, type ReactNode, useContext, useEffect, useState } from "react";
import { Dialog } from "@/components/ui";
import { useWorkspace } from "@/components/workspace/workspace";
import { msg } from "@/lib/i18n/msg";
import { iconOf, isOffered, modules, type Screen, screens } from "@/lib/screens";

const SearchContext = createContext<() => void>(() => {});

/** Opens the screen search. */
export const useScreenSearch = () => useContext(SearchContext);

/** Every word typed must be somewhere in the screen's name, its module or its other names. */
export function finds(haystack: string, typed: string): number {
  const text = haystack.toLowerCase();
  const words = typed.toLowerCase().split(/\s+/).filter(Boolean);
  if (!words.every((w) => text.includes(w))) return 0;
  const first = words[0] ?? "";
  return text.startsWith(first) ? 1 : text.includes(` ${first}`) ? 0.7 : 0.4; // the start of a word first
}

/** Ctrl+K (Cmd+K) from anywhere: type part of a name, Enter opens it in its tab. */
export function ScreenSearchProvider({ children }: { children: ReactNode }) {
  const { access, open: openScreen } = useWorkspace();
  const [open, setOpen] = useState(false);

  useEffect(() => {
    const onKey = (event: KeyboardEvent) => {
      if (
        (event.ctrlKey || event.metaKey) &&
        !event.shiftKey &&
        !event.altKey &&
        event.key.toLowerCase() === "k"
      ) {
        event.preventDefault();
        setOpen(true);
      }
    };
    window.addEventListener("keydown", onKey);
    return () => window.removeEventListener("keydown", onKey);
  }, []);

  const offered = screens.filter((s) => !s.path.includes(":") && isOffered(s, access));
  const moduleOf = (s: Screen) => {
    const title = modules[s.module ?? ""]?.title;
    return title ? msg(title) : "";
  };

  return (
    <SearchContext value={() => setOpen(true)}>
      {children}
      <Dialog
        open={open}
        onOpenChange={setOpen}
        title={msg("nav.search")}
        hideTitle
        className="sm:top-24 sm:translate-y-0"
      >
        <Command label={msg("nav.search")} filter={finds} className="flex max-h-[70dvh] flex-col">
          <div className="flex items-center gap-3 border-line border-b px-4">
            <Search className="size-4 shrink-0 text-muted" aria-hidden />
            <Command.Input
              autoFocus
              placeholder={msg("nav.searchHint")}
              className="h-12 w-full bg-transparent text-base outline-none placeholder:text-muted sm:text-sm"
            />
          </div>
          <Command.List className="min-h-0 overflow-y-auto p-2">
            <Command.Empty className="px-3 py-8 text-center text-muted text-sm">
              {msg("nav.searchNone")}
            </Command.Empty>
            {offered.map((s) => {
              const Icon = iconOf(s);
              return (
                <Command.Item
                  key={s.path}
                  value={`${msg(s.title)} ${moduleOf(s)} ${s.find ? msg(s.find) : ""} ${s.path}`}
                  onSelect={() => {
                    setOpen(false);
                    openScreen(s.path);
                  }}
                  className="flex cursor-pointer items-center gap-3 rounded-md px-3 py-2 text-sm data-[selected=true]:bg-primary-soft data-[selected=true]:text-on-primary-soft pointer-coarse:py-3"
                >
                  <Icon className="size-4 shrink-0" aria-hidden />
                  <span className="min-w-0 flex-1 truncate">{msg(s.title)}</span>
                  <span className="shrink-0 text-muted text-xs">{moduleOf(s)}</span>
                </Command.Item>
              );
            })}
          </Command.List>
        </Command>
      </Dialog>
    </SearchContext>
  );
}
