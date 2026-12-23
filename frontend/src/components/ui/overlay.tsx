"use client";

import { X } from "lucide-react";
import { Dialog as Radix } from "radix-ui";
import type { ComponentProps, ReactNode } from "react";
import { cn } from "@/lib/cn";
import { msg } from "@/lib/i18n/msg";
import { Button } from "./button";

interface OverlayProps {
  open?: boolean;
  onOpenChange?: (open: boolean) => void;
  /** The button that opens it (optional when `open` is controlled). */
  trigger?: ReactNode;
  title: ReactNode;
  description?: ReactNode;
  footer?: ReactNode;
  children?: ReactNode;
  className?: string;
  /** Keeps the title for screen readers only. */
  hideTitle?: boolean;
  /** No way round it (no close button, Esc or click outside), and it covers the page completely. */
  fixed?: boolean;
}

const shade =
  "fixed inset-0 z-40 bg-black/50 data-[state=closed]:animate-out data-[state=open]:animate-in data-[state=closed]:fade-out-0 data-[state=open]:fade-in-0";
const panel =
  "fixed z-50 flex flex-col bg-raised text-ink shadow-xl data-[state=closed]:animate-out data-[state=open]:animate-in";

/** Straight to the first field of a form, not to the close button; on touch screens no keyboard jumps up. */
function focusFirstField(event: Event) {
  const field = (event.currentTarget as HTMLElement).querySelector<HTMLElement>(
    "form :is(input:not([tabindex='-1']), select, textarea, [role=combobox]):not(:disabled)",
  );
  if (!field || window.matchMedia?.("(pointer: coarse)").matches) return;
  event.preventDefault();
  field.focus();
}

function Overlay({
  open,
  onOpenChange,
  trigger,
  title,
  description,
  footer,
  children,
  className,
  hideTitle,
  fixed,
}: OverlayProps) {
  return (
    <Radix.Root open={open} onOpenChange={onOpenChange}>
      {trigger && <Radix.Trigger asChild>{trigger}</Radix.Trigger>}
      <Radix.Portal>
        <Radix.Overlay className={cn(shade, fixed && "bg-canvas")} />
        <Radix.Content
          className={cn(panel, className)}
          onOpenAutoFocus={focusFirstField}
          onEscapeKeyDown={(e) => fixed && e.preventDefault()}
          onInteractOutside={(e) => fixed && e.preventDefault()}
          {...(description ? {} : { "aria-describedby": undefined })}
        >
          <div className={hideTitle ? "sr-only" : "flex items-start justify-between gap-4 px-5 pt-5 pb-3"}>
            <div className="min-w-0">
              <Radix.Title className="font-semibold text-lg leading-tight">{title}</Radix.Title>
              {description && (
                <Radix.Description className="mt-1 text-muted text-sm">{description}</Radix.Description>
              )}
            </div>
            {!fixed && (
              <Radix.Close asChild>
                <Button
                  variant="ghost"
                  size="icon"
                  className="-mt-1.5 -mr-2"
                  aria-label={msg("common.close")}
                >
                  <X />
                </Button>
              </Radix.Close>
            )}
          </div>
          <div className={cn("min-h-0 flex-1 overflow-y-auto", !hideTitle && "px-5 py-2")}>{children}</div>
          {footer && (
            <div className="flex flex-col-reverse gap-2 px-5 pt-3 pb-5 sm:flex-row sm:justify-end">
              {footer}
            </div>
          )}
        </Radix.Content>
      </Radix.Portal>
    </Radix.Root>
  );
}

/** Centred on a desktop, a sheet from the bottom on a phone. */
export function Dialog({ className, ...props }: OverlayProps) {
  return (
    <Overlay
      className={cn(
        "inset-x-0 bottom-0 max-h-[90dvh] rounded-t-xl pb-[env(safe-area-inset-bottom)] data-[state=closed]:slide-out-to-bottom-8 data-[state=open]:slide-in-from-bottom-8 data-[state=closed]:fade-out-0 data-[state=open]:fade-in-0",
        "sm:inset-x-auto sm:top-1/2 sm:bottom-auto sm:left-1/2 sm:w-full sm:max-w-lg sm:-translate-x-1/2 sm:-translate-y-1/2 sm:rounded-xl",
        className,
      )}
      {...props}
    />
  );
}

/** Slides in from a side: menus, filters, record details. */
export function Drawer({ side = "right", className, ...props }: OverlayProps & { side?: "left" | "right" }) {
  return (
    <Overlay
      className={cn(
        "inset-y-0 w-[min(24rem,88vw)]",
        side === "left"
          ? "left-0 data-[state=closed]:slide-out-to-left data-[state=open]:slide-in-from-left"
          : "right-0 data-[state=closed]:slide-out-to-right data-[state=open]:slide-in-from-right",
        className,
      )}
      {...props}
    />
  );
}

/** A button inside an overlay that also closes it. */
export function OverlayClose(props: ComponentProps<typeof Button>) {
  return (
    <Radix.Close asChild>
      <Button variant="secondary" {...props} />
    </Radix.Close>
  );
}

/** "Are you sure?" before something that cannot be undone. */
export function ConfirmDialog({
  confirmLabel,
  onConfirm,
  danger,
  loading,
  ...props
}: Omit<OverlayProps, "footer"> & {
  confirmLabel: ReactNode;
  onConfirm: () => void;
  danger?: boolean;
  loading?: boolean;
}) {
  return (
    <Dialog
      footer={
        <>
          <OverlayClose>{msg("common.cancel")}</OverlayClose>
          <Button variant={danger ? "danger" : "primary"} loading={loading} onClick={onConfirm}>
            {confirmLabel}
          </Button>
        </>
      }
      {...props}
    />
  );
}
