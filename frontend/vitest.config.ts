import { fileURLToPath } from "node:url";
import { defineConfig } from "vitest/config";

export default defineConfig({
  resolve: { alias: { "@": fileURLToPath(new URL("./src", import.meta.url)) } },
  // Screens in jsdom are slow on a busy PC, hence the long limit.
  test: { include: ["src/**/*.test.{ts,tsx}"], testTimeout: 20_000 },
});
