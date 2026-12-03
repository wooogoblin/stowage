import { createApp } from "vue";
import { createPinia } from "pinia";
import { Dialog, Loading, Notify, Quasar } from "quasar";
import quasarLang from "quasar/lang/ru";
import iconSet from "quasar/icon-set/material-symbols-outlined";
import "@quasar/extras/material-symbols-outlined/material-symbols-outlined.css";
import "quasar/dist/quasar.sass";
import "@/css/app.scss";
import App from "./App.vue";
import router from "./router";
import { useAuthStore } from "./stores/auth";

const app = createApp(App);
app.use(createPinia());
app.use(Quasar, {
    lang: quasarLang,
    iconSet,
    config: { dark: "auto" },
    plugins: { Notify, Dialog, Loading },
});

useAuthStore().bindUnauthorized(() => {
    void router.push({ name: "login" });
});

app.use(router);
app.mount("#app");
