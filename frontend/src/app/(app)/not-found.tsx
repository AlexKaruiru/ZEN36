import { Button, EmptyState } from "@/components/ui";
import { ScreenLink } from "@/components/workspace/workspace";
import { msg } from "@/lib/i18n/msg";

export default function NotFound() {
  return (
    <EmptyState
      title={msg("notFound.title")}
      description={msg("notFound.body")}
      action={
        <Button asChild>
          <ScreenLink href="/">{msg("nav.home")}</ScreenLink>
        </Button>
      }
    />
  );
}
