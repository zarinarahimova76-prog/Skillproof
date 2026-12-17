import { defineConfig } from "vite";
import react from "@vitejs/plugin-react";
import tailwindcss from "@tailwindcss/vite";

// В dev-режиме запросы /api проксируются на backend (docker compose публикует его на :8081).
export default defineConfig({
  plugins: [react(), tailwindcss()],
  server: { port: 3000, proxy: { "/api": { target: process.env.API_PROXY ?? "http://localhost:8081", changeOrigin: true } } },
});
