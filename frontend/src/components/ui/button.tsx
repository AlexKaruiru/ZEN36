import { cva, type VariantProps } from "class-variance-authority";
import { LoaderCircle } from "lucide-react";
import { Slot } from "radix-ui";
import type { ComponentProps } from "react";
import { cn } from "@/lib/cn";

const button = cva(
  "inline-flex shrink-0 items-center justify-center gap-2 whitespace-nowrap rounded-md font-medium text-sm transition-colors disabled:pointer-events-none disabled:opacity-50 aria-disabled:pointer-events-none aria-disabled:opacity-50 [&_svg]:size-4 [&_svg]:shrink-0",
  {
    variants: {
      variant: {
        primary: "bg-primary text-on-primary hover:bg-primary-strong",
        secondary: "border border-line bg-surface text-ink hover:bg-subtle",
        soft: "bg-primary-soft text-on-primary-soft hover:bg-primary-soft/70",
        ghost: "text-ink hover:bg-subtle",
        danger: "bg-danger text-on-danger hover:bg-danger/85",
        link: "text-primary underline-offset-4 hover:underline",
      },
      /** Taller on touch screens: at least 40 px to hit with a thumb. */
      size: {
        sm: "h-8 px-3 pointer-coarse:h-10",
        md: "h-9 px-4 pointer-coarse:h-11",
        lg: "h-11 px-6 text-base",
        icon: "size-9 pointer-coarse:size-11",
      },
    },
    defaultVariants: { variant: "primary", size: "md" },
  },
);

export interface ButtonProps extends ComponentProps<"button">, VariantProps<typeof button> {
  /** Shows a spinner and blocks clicks. */
  loading?: boolean;
  /** Puts the look on the child instead, e.g. a <Link>. */
  asChild?: boolean;
}

export function Button({
  variant,
  size,
  loading,
  asChild,
  className,
  disabled,
  children,
  type,
  ...props
}: ButtonProps) {
  const classes = cn(button({ variant, size }), className);
  if (asChild) {
    return (
      <Slot.Root className={classes} {...props}>
        {children}
      </Slot.Root>
    );
  }
  return (
    <button
      type={type ?? "button"}
      className={classes}
      disabled={disabled || loading}
      aria-busy={loading || undefined}
      {...props}
    >
      {loading && <LoaderCircle className="animate-spin" aria-hidden />}
      {children}
    </button>
  );
}

/** A link inside text or a list of facts; asChild with a <ScreenLink>. */
export function TextLink({ asChild, className, ...props }: ComponentProps<"a"> & { asChild?: boolean }) {
  const Tag = asChild ? Slot.Root : "a";
  return <Tag className={cn("text-primary underline-offset-4 hover:underline", className)} {...props} />;
}
