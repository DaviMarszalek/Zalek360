import { defineConfig, devices } from "@playwright/test";

// Ensaio da apresentação: percorre o roteiro (docs/apresentacao/ROTEIRO.md) no ambiente zalek360-apresentacao
// (http://localhost:3300), gera as capturas do plano B e grava um vídeo. Não faz parte de "npm run e2e".
//   npx playwright test -c playwright.apresentacao.config.ts
// Depois rode scripts/apresentacao/resetar.ps1 para deixar o ambiente limpo de novo.
export default defineConfig({
  testDir: "./e2e-apresentacao",
  fullyParallel: false,
  workers: 1,
  reporter: "list",
  timeout: 300_000,
  expect: { timeout: 20_000 },
  outputDir: "../data/apresentacao/resultados",
  use: {
    ...devices["Desktop Edge"],
    channel: "msedge",
    baseURL: process.env.E2E_BASE_URL ?? "http://localhost:3300",
    headless: true,
    viewport: { width: 1280, height: 800 },
    video: { mode: "on", size: { width: 1280, height: 800 } },
    acceptDownloads: true,
  },
});
