import type { NextConfig } from "next";

const config: NextConfig = {
  // The BFF (src/app/api/[...path]) is the only thing that talks to the backend.
  poweredByHeader: false,
};

export default config;
