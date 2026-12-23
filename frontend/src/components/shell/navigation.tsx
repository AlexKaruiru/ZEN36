"use client";

import {
  ChevronRight,
  Home,
  type LucideIcon,
  Menu as MenuIcon,
  PanelLeftClose,
  PanelLeftOpen,
  Search,
  Star,
} from "lucide-react";
import { Fragment, useEffect, useId, useState } from "react";
import { Button, Drawer, Menu, MenuItem, MenuLabel } from "@/components/ui";
import { ScreenLink, useWorkspace } from "@/components/workspace/workspace";
import { cn } from "@/lib/cn";
import { msg } from "@/lib/i18n/msg";
import {
  groupMenu,
  homePath,
  iconOf,
  type MenuModule,
  matchScreen,
  menuOf,
  type Screen,
} from "@/lib/screens";
import { sectionKey, useMenu } from "./menu-state";
import { useScreenSearch } from "./screen-search";

function Brand({ short }: { short?: boolean }) {
  return (
    <ScreenLink href={homePath} className="flex items-center gap-2.5 font-semibold text-lg tracking-tight">
      <span
        className="flex size-7 shrink-0 items-center justify-center rounded-md bg-primary font-bold text-on-primary text-sm"
        aria-hidden
      >
        Z
      </span>
      <span className={short ? "sr-only" : undefined}>{msg("app.title")}</span>
    </ScreenLink>
  );
}

const row = "flex w-full items-center gap-2.5 rounded-md px-3 py-2 text-sm pointer-coarse:py-3";
const quiet = "text-muted hover:bg-subtle hover:text-ink";
const chosen = "bg-primary-soft font-medium text-on-primary-soft";

/** The module of the tab on show. */
function useActiveModule() {
  const { active } = useWorkspace();
  return (active && matchScreen(active)?.screen.module) || null;
}

function PlannedMark({ screen }: { screen: Screen }) {
  if (!screen.planned) return null;
  return (
    <span
      title={msg("planned.mark")}
      className="ml-auto size-1.5 shrink-0 rounded-full border border-line-strong"
    >
      <span className="sr-only">{`, ${msg("planned.mark")}`}</span>
    </span>
  );
}

/** A screen, with a star to pin it. The star shows on hover or focus, always on touch screens and when pinned. */
function ScreenRow({
  screen,
  icon: Icon,
  onNavigate,
}: {
  screen: Screen;
  icon?: LucideIcon;
  onNavigate?: () => void;
}) {
  const { active } = useWorkspace();
  const { isFavourite, toggleFavourite } = useMenu();
  const here = screen.path === active;
  const pinned = isFavourite(screen.path);
  const label = msg(pinned ? "menu.unpin" : "menu.pin", { title: msg(screen.title) });
  return (
    <li className="group/row relative">
      <ScreenLink
        href={screen.path}
        onClick={onNavigate}
        aria-current={here ? "page" : undefined}
        className={cn(row, "py-1.5 pr-9", here ? chosen : quiet)}
      >
        {Icon && <Icon className="size-4 shrink-0" aria-hidden />}
        <span className="min-w-0">{msg(screen.title)}</span>
        <PlannedMark screen={screen} />
      </ScreenLink>
      <button
        type="button"
        aria-pressed={pinned}
        aria-label={label}
        title={label}
        onClick={() => toggleFavourite(screen.path)}
        className={cn(
          "absolute top-1/2 right-1 flex size-7 -translate-y-1/2 items-center justify-center rounded text-muted hover:text-primary pointer-coarse:size-9",
          !pinned &&
            "opacity-0 focus-visible:opacity-100 group-hover/row:opacity-100 pointer-coarse:opacity-60",
        )}
      >
        <Star className={cn("size-3.5", pinned && "fill-current text-primary")} aria-hidden />
      </button>
    </li>
  );
}

/** One module: its sections, each of which folds too. A module without headings lists its screens directly. */
function ModuleGroup({ module, onNavigate }: { module: MenuModule; onNavigate?: () => void }) {
  const id = useId();
  const { active } = useWorkspace();
  const { isModuleOpen, isSectionOpen, setOpen } = useMenu();
  const { code, title, icon: Icon, sections } = module;
  const open = isModuleOpen(module);
  const current = useActiveModule() === code;
  return (
    <li>
      <button
        type="button"
        aria-expanded={open}
        aria-controls={id}
        onClick={() => setOpen(code, !open)}
        className={cn(
          row,
          "text-left",
          current && !open ? chosen : open ? "font-medium text-ink hover:bg-subtle" : quiet,
        )}
      >
        <Icon className={cn("size-4 shrink-0", current && "text-primary")} aria-hidden />
        <span className="min-w-0 flex-1 truncate">{msg(title)}</span>
        <ChevronRight
          className={cn("size-4 shrink-0 text-muted transition-transform", open && "rotate-90")}
          aria-hidden
        />
      </button>
      <div id={id} hidden={!open} className="mt-0.5 mb-2 ml-5 border-line border-l pl-2">
        {sections.map((section, i) => {
          const key = sectionKey(code, section.title);
          const shown = !section.title || isSectionOpen(module, section.title);
          const inside = section.screens.some((s) => s.path === active);
          return (
            <div key={key}>
              {section.title && (
                <button
                  type="button"
                  aria-expanded={shown}
                  aria-controls={`${id}-${i}`}
                  onClick={() => setOpen(key, !shown)}
                  className={cn(row, "py-1.5 text-left", inside && !shown ? chosen : quiet)}
                >
                  <span className="min-w-0 flex-1 truncate">{msg(section.title)}</span>
                  <ChevronRight
                    className={cn("size-3.5 shrink-0 transition-transform", shown && "rotate-90")}
                    aria-hidden
                  />
                </button>
              )}
              <ul
                id={`${id}-${i}`}
                hidden={!shown}
                className={cn(section.title && "mb-1.5 ml-3 border-line border-l pl-1")}
              >
                {section.screens.map((s) => (
                  <ScreenRow key={s.path} screen={s} onNavigate={onNavigate} />
                ))}
              </ul>
            </div>
          );
        })}
      </div>
    </li>
  );
}

const heading = "flex min-h-7 items-center justify-between px-3 font-medium text-muted text-xs";

/** Home, favourites, then the modules under their groups. Any number may be open; it stays as the user left it. */
function FullMenu({ onNavigate }: { onNavigate?: () => void }) {
  const { active, access } = useWorkspace();
  const { favourites, foldAll, isModuleOpen } = useMenu();
  const menu = menuOf(access);
  const canFold = menu.filter(isModuleOpen).length > 1;

  return (
    <nav aria-label={msg("nav.main")} className="space-y-4">
      <ul>
        <li>
          <ScreenLink
            href={homePath}
            onClick={onNavigate}
            aria-current={active === homePath ? "page" : undefined}
            className={cn(row, active === homePath ? chosen : quiet)}
          >
            <Home className="size-4 shrink-0" aria-hidden />
            {msg("nav.home")}
          </ScreenLink>
        </li>
      </ul>
      {favourites.length > 0 && (
        <div>
          <p className={heading}>{msg("menu.favourites")}</p>
          <ul aria-label={msg("menu.favourites")}>
            {favourites.map((s) => (
              <ScreenRow key={s.path} screen={s} icon={iconOf(s)} onNavigate={onNavigate} />
            ))}
          </ul>
        </div>
      )}
      {groupMenu(menu).map((group, i) => (
        <div key={group.title ?? ""}>
          {(group.title || (i === 0 && canFold)) && (
            <div className={heading}>
              {group.title ? msg(group.title) : <span />}
              {i === 0 && canFold && (
                <button
                  type="button"
                  onClick={() => foldAll(menu)}
                  className="rounded px-1 hover:text-ink hover:underline"
                >
                  {msg("menu.foldAll")}
                </button>
              )}
            </div>
          )}
          <ul className="space-y-0.5">
            {group.modules.map((m) => (
              <ModuleGroup key={m.code} module={m} onNavigate={onNavigate} />
            ))}
          </ul>
        </div>
      ))}
    </nav>
  );
}

const railButton = "flex size-11 items-center justify-center rounded-md";

/** Only icons; a module's submenu opens beside it. */
function IconMenu() {
  const { active, access, open } = useWorkspace();
  const { favourites } = useMenu();
  const module = useActiveModule();
  return (
    <nav aria-label={msg("nav.main")}>
      <ul className="flex flex-col items-center gap-0.5">
        <li>
          <ScreenLink
            href={homePath}
            title={msg("nav.home")}
            aria-label={msg("nav.home")}
            aria-current={active === homePath ? "page" : undefined}
            className={cn(railButton, active === homePath ? chosen : quiet)}
          >
            <Home className="size-5" aria-hidden />
          </ScreenLink>
        </li>
        {favourites.length > 0 && (
          <li>
            <Menu
              side="right"
              align="start"
              className="min-w-60"
              trigger={
                <button
                  type="button"
                  title={msg("menu.favourites")}
                  aria-label={msg("menu.favourites")}
                  className={cn(railButton, "data-[state=open]:bg-subtle", quiet)}
                >
                  <Star className="size-5" aria-hidden />
                </button>
              }
            >
              <p className="px-2.5 pt-1.5 pb-1 font-semibold text-sm">{msg("menu.favourites")}</p>
              {favourites.map((s) => {
                const Icon = iconOf(s);
                return (
                  <MenuItem
                    key={s.path}
                    onSelect={() => open(s.path)}
                    className={cn(s.path === active && chosen)}
                  >
                    <Icon aria-hidden />
                    {msg(s.title)}
                    <PlannedMark screen={s} />
                  </MenuItem>
                );
              })}
            </Menu>
          </li>
        )}
        {groupMenu(menuOf(access)).map((group) => (
          <Fragment key={group.title ?? ""}>
            {group.title && <li aria-hidden className="my-1 h-px w-8 bg-line" />}
            {group.modules.map(({ code, title, icon: Icon, sections }) => (
              <li key={code}>
                <Menu
                  side="right"
                  align="start"
                  className="min-w-60"
                  trigger={
                    <button
                      type="button"
                      title={msg(title)}
                      aria-label={msg(title)}
                      className={cn(
                        railButton,
                        "data-[state=open]:bg-subtle",
                        module === code ? chosen : quiet,
                      )}
                    >
                      <Icon className="size-5" aria-hidden />
                    </button>
                  }
                >
                  <p className="px-2.5 pt-1.5 pb-1 font-semibold text-sm">{msg(title)}</p>
                  {sections.map((section) => (
                    <Fragment key={section.title ?? ""}>
                      {section.title && <MenuLabel className="pt-2 pb-1">{msg(section.title)}</MenuLabel>}
                      {section.screens.map((s) => (
                        <MenuItem
                          key={s.path}
                          onSelect={() => open(s.path)}
                          className={cn(s.path === active && chosen)}
                        >
                          {msg(s.title)}
                          <PlannedMark screen={s} />
                        </MenuItem>
                      ))}
                    </Fragment>
                  ))}
                </Menu>
              </li>
            ))}
          </Fragment>
        ))}
      </ul>
    </nav>
  );
}

function SearchButton({ short, onOpen }: { short?: boolean; onOpen?: () => void }) {
  const search = useScreenSearch();
  const open = () => {
    onOpen?.();
    search();
  };
  if (short) {
    return (
      <button
        type="button"
        onClick={open}
        title={`${msg("nav.search")} (Ctrl+K)`}
        aria-label={msg("nav.search")}
        className={cn(railButton, quiet)}
      >
        <Search className="size-5" aria-hidden />
      </button>
    );
  }
  return (
    <button
      type="button"
      onClick={open}
      className="flex h-9 w-full items-center gap-2.5 rounded-md border border-line-strong px-3 text-muted text-sm hover:text-ink pointer-coarse:h-11"
    >
      <Search className="size-4 shrink-0" aria-hidden />
      {msg("nav.search")}
      <kbd className="ml-auto font-sans text-xs pointer-coarse:hidden">Ctrl K</kbd>
    </button>
  );
}

/** From laptop width up. Collapses to icons (button or Ctrl+B) and stays that way on this device. */
export function Sidebar() {
  const { collapsed, setCollapsed } = useMenu();

  useEffect(() => {
    const onKey = (event: KeyboardEvent) => {
      if (
        !(event.ctrlKey || event.metaKey) ||
        event.shiftKey ||
        event.altKey ||
        event.key.toLowerCase() !== "b"
      )
        return;
      const typing = "input, textarea, select, [contenteditable=true]"; // Ctrl+B is bold in an editor
      if (event.target instanceof Element && event.target.closest(typing)) return;
      event.preventDefault();
      setCollapsed(!collapsed);
    };
    window.addEventListener("keydown", onKey);
    return () => window.removeEventListener("keydown", onKey);
  }, [collapsed, setCollapsed]);

  const label = msg(collapsed ? "nav.expand" : "nav.collapse");
  return (
    <aside
      className={cn(
        "sticky top-0 hidden h-dvh shrink-0 flex-col border-line border-r bg-surface transition-[width] duration-200 lg:flex print:hidden",
        collapsed ? "w-16" : "w-64",
      )}
    >
      <div
        className={cn(
          "flex h-14 shrink-0 items-center border-line border-b",
          collapsed ? "justify-center" : "px-5",
        )}
      >
        <Brand short={collapsed} />
      </div>
      <div className={cn("shrink-0 pt-3", collapsed ? "flex justify-center" : "px-3")}>
        <SearchButton short={collapsed} />
      </div>
      <div
        className={cn(
          "relative min-h-0 flex-1 overflow-y-auto overflow-x-hidden py-3",
          collapsed ? "[scrollbar-width:none]" : "px-3 [scrollbar-gutter:stable] [scrollbar-width:thin]",
        )}
      >
        {collapsed ? <IconMenu /> : <FullMenu />}
      </div>
      <div className={cn("shrink-0 border-line border-t py-2", collapsed ? "flex justify-center" : "px-3")}>
        <button
          type="button"
          onClick={() => setCollapsed(!collapsed)}
          title={`${label} (Ctrl+B)`}
          aria-label={label}
          className={cn(collapsed ? railButton : row, quiet)}
        >
          {collapsed ? (
            <PanelLeftOpen className="size-5" aria-hidden />
          ) : (
            <PanelLeftClose className="size-4" aria-hidden />
          )}
          {!collapsed && label}
        </button>
      </div>
    </aside>
  );
}

/** Phones and tablets: the full menu in a drawer. */
export function MobileMenu() {
  const [open, setOpen] = useState(false);
  const close = () => setOpen(false);
  return (
    <div className="flex items-center gap-1 lg:hidden">
      <Drawer
        side="left"
        open={open}
        onOpenChange={setOpen}
        title={msg("nav.menu")}
        trigger={
          <Button variant="ghost" size="icon" aria-label={msg("nav.menu")}>
            <MenuIcon />
          </Button>
        }
      >
        <div className="-mx-2 space-y-3">
          <SearchButton onOpen={close} />
          <FullMenu onNavigate={close} />
        </div>
      </Drawer>
      <Brand />
    </div>
  );
}
