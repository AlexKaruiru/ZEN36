import type { NextConfig } from "next";

const config: NextConfig = {
  // The BFF (src/app/api/[...path]) is the only thing that talks to the backend.
  poweredByHeader: false,
  // The rules on what a page may run differ per page: src/lib/content-policy.ts.
  headers: async () => [
    {
      source: "/:path*",
      headers: [
        { key: "X-Content-Type-Options", value: "nosniff" },
        { key: "X-Frame-Options", value: "DENY" },
        { key: "Referrer-Policy", value: "same-origin" },
        { key: "Permissions-Policy", value: "camera=(), microphone=(), geolocation=(self), payment=()" },
      ],
    },
  ],
  // Our own rules live in /CLAUDE.md and .claude/rules; do not let `next dev` write an AGENTS.md here.
  agentRules: false,
  // Uploads pass through src/proxy.ts, which keeps only the first 10 MB unless told otherwise. The backend sets the real limit.
  experimental: { agentUpgrade: false, proxyClientMaxBodySize: "100mb" },
};

export default config;
