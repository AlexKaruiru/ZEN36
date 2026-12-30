"use client";

import { Component, type ReactNode } from "react";
import { Alert, Button } from "@/components/ui";
import { msg } from "@/lib/i18n/msg";

/** A screen that breaks shows this in its own tab; the other tabs and what is typed in them stay. */
export class ScreenBoundary extends Component<{ children: ReactNode }, { broken: boolean }> {
  override state = { broken: false };

  static getDerivedStateFromError() {
    return { broken: true };
  }

  override render() {
    if (!this.state.broken) return this.props.children;
    return (
      <Alert tone="danger" title={msg("screen.broken")}>
        <p>{msg("screen.brokenBody")}</p>
        <Button variant="secondary" size="sm" onClick={() => this.setState({ broken: false })}>
          {msg("common.retry")}
        </Button>
      </Alert>
    );
  }
}
