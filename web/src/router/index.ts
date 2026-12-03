import { createRouter, createWebHistory } from "vue-router";
import { useAuthStore } from "@/stores/auth";

const router = createRouter({
    history: createWebHistory(),
    routes: [
        {
            path: "/login",
            name: "login",
            component: () => import("@/pages/LoginPage.vue"),
            meta: { public: true },
        },
        {
            path: "/",
            component: () => import("@/layouts/MainLayout.vue"),
            children: [
                { path: "", redirect: { name: "placements" } },
                {
                    path: "placements",
                    name: "placements",
                    component: () => import("@/pages/PlacementsPage.vue"),
                },
                {
                    path: "categories/:id?",
                    name: "categories",
                    component: () => import("@/pages/CategoriesPage.vue"),
                },
                {
                    path: "rules",
                    name: "rules",
                    component: () => import("@/pages/RulesPage.vue"),
                },
                {
                    path: "journal",
                    name: "journal",
                    component: () => import("@/pages/JournalPage.vue"),
                },
                {
                    path: "settings",
                    name: "settings",
                    component: () => import("@/pages/SettingsPage.vue"),
                },
            ],
        },
        { path: "/:pathMatch(.*)*", redirect: { name: "placements" } },
    ],
});

router.beforeEach(async to => {
    const auth = useAuthStore();
    if (auth.state === "unknown") {
        try {
            await auth.check();
        } catch {
            return true;
        }
    }
    if (to.meta.public) {
        return auth.state === "authenticated" ? { name: "placements" } : true;
    }
    return auth.state === "authenticated" ? true : { name: "login" };
});

export default router;
