import react from "@vitejs/plugin-react";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { defineConfig } from "vitest/config";

export default defineConfig({
  plugins: [react()],
  resolve: {
    alias: { "@": path.resolve(fileURLToPath(new URL(".", import.meta.url))) },
  },
  test: {
    environment: "jsdom",
    include: ["features/**/*.test.{ts,tsx}", "utils/**/*.test.ts"],
    // Testes com muita digitação (userEvent) ficam perto dos 5 s padrão em máquina carregada.
    testTimeout: 20_000,
  },
});
