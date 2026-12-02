import { createApp } from "vue";
import { createPinia } from "pinia";
import App from "./App.vue";
import { initAuth } from "./auth/auth";
import router from "./router";
import "./styles/global.css";

const start = async () => {
  // Finish any sign-in redirect before rendering, so the first API call already has a token.
  const ready = await initAuth();
  if (!ready) {
    return; // The browser is navigating to the sign-in page.
  }

  const app = createApp(App);
  app.use(createPinia());
  app.use(router);
  app.mount("#app");
};

start().catch((error: unknown) => {
  console.error(error);
  const root = document.getElementById("app");
  if (root) {
    root.textContent = `The app could not start: ${error instanceof Error ? error.message : String(error)}`;
  }
});
