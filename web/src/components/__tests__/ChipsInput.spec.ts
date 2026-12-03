import { describe, expect, it } from "vitest";
import { mount } from "@vue/test-utils";
import { Quasar } from "quasar";
import ChipsInput from "../ChipsInput.vue";
import { withI18n } from "@/test/i18n";

function mountInput(modelValue: string[]) {
    return mount(ChipsInput, {
        props: {
            modelValue,
            label: "Расширения файлов",
            "onUpdate:modelValue": () => {},
        },
        global: { plugins: [Quasar, withI18n()] },
    });
}

describe("ChipsInput", () => {
    it("adds a trimmed value on Enter and clears the field", async () => {
        const wrapper = mountInput(["flac"]);
        const input = wrapper.get('input[aria-label="Расширения файлов"]');
        await input.setValue("  mp3 ");
        await input.trigger("keydown", { key: "Enter" });
        expect(wrapper.emitted("update:modelValue")).toEqual([[["flac", "mp3"]]]);
        expect((input.element as HTMLInputElement).value).toBe("");
    });

    it("adds a value with the plus button", async () => {
        const wrapper = mountInput([]);
        await wrapper.get('input[aria-label="Расширения файлов"]').setValue("mkv");
        await wrapper.get('[aria-label="Добавить: Расширения файлов"]').trigger("click");
        expect(wrapper.emitted("update:modelValue")).toEqual([[["mkv"]]]);
    });

    it.each(["flac", "   "])("ignores «%s» as a duplicate or blank value", async value => {
        const wrapper = mountInput(["flac"]);
        const input = wrapper.get('input[aria-label="Расширения файлов"]');
        await input.setValue(value);
        await input.trigger("keydown", { key: "Enter" });
        expect(wrapper.emitted("update:modelValue")).toBeUndefined();
    });

    it("removes a chip", async () => {
        const wrapper = mountInput(["flac", "mp3", "ape"]);
        await wrapper.findAll(".q-chip__icon--remove")[1].trigger("click");
        expect(wrapper.emitted("update:modelValue")).toEqual([[["flac", "ape"]]]);
    });
});
