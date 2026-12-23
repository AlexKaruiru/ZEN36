"use client";

import { ChevronDown, X } from "lucide-react";
import { type KeyboardEvent, useEffect, useRef } from "react";
import { Button, Menu, MenuItem, MenuLabel, MenuSeparator } from "@/components/ui";
import { cn } from "@/lib/cn";
import { msg } from "@/lib/i18n/msg";
import { homePath, iconOf, matchScreen } from "@/lib/screens";
import { panelId, tabId, useWorkspace } from "./workspace";

function UnsavedDot() {
  return (
    <span className="size-2 shrink-0 rounded-full bg-warning">
      <span className="sr-only">{`, ${msg("tabs.unsaved")}`}</span>
    </span>
  );
}

/** The open screens under the header. Swipe or turn the mouse wheel to reach tabs that do not fit, or use the list. */
export function TabBar() {
  const { tabs, active, unsaved, open, close } = useWorkspace();
  const strip = useRef<HTMLDivElement>(null);

  // biome-ignore lint/correctness/useExhaustiveDependencies: runs when another tab shows, or one gets wider
  useEffect(() => {
    const tab = strip.current?.querySelector("[aria-selected=true]")?.parentElement;
    tab?.scrollIntoView({ block: "nearest", inline: "nearest" }); // the whole tab, with its close button
  }, [active, tabs.length, unsaved]);

  useEffect(() => {
    const el = strip.current;
    if (!el) return;
    const wheel = (event: WheelEvent) => {
      if (el.scrollWidth <= el.clientWidth || Math.abs(event.deltaX) > Math.abs(event.deltaY)) return;
      event.preventDefault();
      el.scrollLeft += event.deltaY;
    };
    el.addEventListener("wheel", wheel, { passive: false });
    return () => el.removeEventListener("wheel", wheel);
  }, []);

  const onKeyDown = (event: KeyboardEvent, index: number) => {
    const step = { ArrowRight: 1, ArrowLeft: -1 }[event.key];
    const here = tabs[index];
    if (step) {
      const next = tabs[(index + step + tabs.length) % tabs.length];
      if (!next) return;
      event.preventDefault();
      open(next.path);
      document.getElementById(tabId(next.path))?.focus();
    } else if (event.key === "Delete" && here && here.path !== homePath) {
      event.preventDefault();
      close([here.path]);
    }
  };

  return (
    <div className="sticky top-14 z-20 flex h-11 items-end gap-1 border-line border-b bg-surface pr-2 pl-2 sm:pl-4 print:hidden">
      <div
        ref={strip}
        role="tablist"
        aria-label={msg("tabs.open")}
        className="relative flex min-w-0 flex-1 gap-1 overflow-x-auto [scrollbar-width:none]"
      >
        {tabs.map(({ path }, index) => {
          const match = matchScreen(path);
          if (!match) return null;
          const { title } = match.screen;
          const Icon = iconOf(match.screen);
          const selected = path === active;
          return (
            // biome-ignore lint/a11y/noStaticElementInteractions: middle-click is a mouse extra; keyboards use Delete
            <div
              key={path}
              role="presentation"
              onAuxClick={(e) => e.button === 1 && path !== homePath && close([path])}
              onMouseDown={(e) => e.button === 1 && e.preventDefault()}
              className={cn(
                "flex h-9.5 shrink-0 items-center rounded-t-md border border-b-0 text-sm",
                selected ? "border-line bg-canvas text-ink" : "border-transparent text-muted hover:bg-subtle",
              )}
            >
              <button
                type="button"
                role="tab"
                id={tabId(path)}
                aria-selected={selected}
                aria-controls={panelId(path)}
                tabIndex={selected || (active === null && index === 0) ? 0 : -1}
                onClick={() => open(path)}
                onKeyDown={(e) => onKeyDown(e, index)}
                className={cn(
                  "flex h-full items-center gap-2 rounded-t-md pl-3 focus-visible:-outline-offset-2",
                  path === homePath ? "pr-3" : "pr-1",
                )}
              >
                <Icon className={cn("size-4 shrink-0", selected && "text-primary")} aria-hidden />
                <span className={cn("max-w-32 truncate sm:max-w-44", path === homePath && "max-sm:sr-only")}>
                  {msg(title)}
                </span>
                {unsaved.has(path) && <UnsavedDot />}
              </button>
              {path !== homePath && (
                <button
                  type="button"
                  tabIndex={-1}
                  aria-label={msg("tabs.close", { title: msg(title) })}
                  onClick={() => close([path])}
                  className="mr-1 flex size-6 items-center justify-center rounded text-muted hover:bg-line hover:text-ink pointer-coarse:size-9"
                >
                  <X className="size-3.5" aria-hidden />
                </button>
              )}
            </div>
          );
        })}
      </div>
      {tabs.length > 1 && (
        <Menu
          trigger={
            <Button variant="ghost" size="icon" className="mb-0.5" aria-label={msg("tabs.list")}>
              <ChevronDown />
            </Button>
          }
        >
          <MenuLabel>{msg("tabs.open")}</MenuLabel>
          {tabs.map(({ path }) => {
            const match = matchScreen(path);
            if (!match) return null;
            const Icon = iconOf(match.screen);
            return (
              <MenuItem
                key={path}
                onSelect={() => open(path)}
                className={cn(path === active && "font-medium")}
              >
                <Icon className="text-muted" aria-hidden />
                <span className="flex-1">{msg(match.screen.title)}</span>
                {unsaved.has(path) && <UnsavedDot />}
              </MenuItem>
            );
          })}
          <MenuSeparator />
          <MenuItem onSelect={() => close(tabs.filter((t) => t.path !== active).map((t) => t.path))}>
            {msg("tabs.closeOthers")}
          </MenuItem>
          <MenuItem onSelect={() => close(tabs.map((t) => t.path))}>{msg("tabs.closeAll")}</MenuItem>
        </Menu>
      )}
    </div>
  );
}
