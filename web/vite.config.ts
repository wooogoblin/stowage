import { fileURLToPath, URL } from "node:url";
import { defineConfig } from "vitest/config";
import vue from "@vitejs/plugin-vue";
import { quasar } from "@quasar/vite-plugin";
import { mockApiPlugin } from "./mock/plugin";

export default defineConfig(({ mode }) => ({
    plugins: [
        vue(),
        quasar({ sassVariables: fileURLToPath(new URL("./src/css/quasar.variables.scss", import.meta.url)) }),
        ...(mode === "mock" ? [mockApiPlugin()] : []),
    ],
    resolve: {
        alias: {
            "@": fileURLToPath(new URL("./src", import.meta.url)),
        },
    },
    server: {
        host: "127.0.0.1",
        port: 5173,
        proxy:
            mode === "mock"
                ? undefined
                : {
                      "/api": "http://localhost:5080",
                  },
    },
    test: {
        environment: "jsdom",
        include: ["src/**/__tests__/**/*.spec.ts"],
        env: {
            TZ: "UTC",
        },
    },
}));
