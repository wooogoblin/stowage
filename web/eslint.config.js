import js from "@eslint/js";
import ts from "@typescript-eslint/eslint-plugin";
import vue from "eslint-plugin-vue";
import parserVue from "vue-eslint-parser";
import tsParser from "@typescript-eslint/parser";
import stylistic from "@stylistic/eslint-plugin";
import globals from "globals";
import prettier from "eslint-plugin-prettier/recommended";

const prettierOptions = {
    endOfLine: "auto",
    semi: true,
    singleQuote: false,
    tabWidth: 4,
    trailingComma: "es5",
    printWidth: 100,
    vueIndentScriptAndStyle: false,
    arrowParens: "avoid",
};

export default [
    {
        languageOptions: {
            globals: {
                ...globals.browser,
                ...globals.node,
            },
            parser: parserVue,
            parserOptions: {
                ecmaVersion: "latest",
                sourceType: "module",
                extraFileExtensions: [".vue"],
                parser: tsParser,
            },
        },
        plugins: {
            vue,
            "@typescript-eslint": ts,
            "@stylistic": stylistic,
        },
    },
    {
        ignores: ["node_modules/*", "dist/*"],
    },
    {
        files: ["**/*.{js,ts,vue}"],
        rules: {
            ...js.configs.recommended.rules,
            ...ts.configs["eslint-recommended"].overrides[0].rules,
            ...ts.configs.recommended.rules,
            ...vue.configs.recommended.rules,
            "no-undef": "off",
            "id-match": ["error", "^[a-zA-Z_$][a-zA-Z0-9_$]*$"],
            "comma-dangle": ["error", "always-multiline"],
            eqeqeq: ["error", "allow-null"],
            "keyword-spacing": [
                "error",
                {
                    overrides: {
                        catch: { after: false },
                        for: { after: false },
                        if: { after: false },
                        switch: { after: false },
                        while: { after: false },
                    },
                },
            ],
            quotes: ["error", "double"],
            "no-alert": "error",
            "no-console": "error",
            "no-var": "error",
            "prefer-const": "error",
            semi: "error",
            "brace-style": ["error", "1tbs", { allowSingleLine: true }],
            "@typescript-eslint/no-unused-expressions": "off",
            "@typescript-eslint/no-non-null-assertion": "off",
            "@typescript-eslint/no-unused-vars": ["error", { args: "none" }],
            "vue/attributes-order": "off",
            "vue/eqeqeq": "error",
            "vue/valid-v-for": "error",
            "vue/require-v-for-key": "error",
            "vue/require-default-prop": "off",
            "vue/multi-word-component-names": "off",
            "vue/attribute-hyphenation": ["error", "always"],
            "vue/html-indent": [
                "error",
                4,
                {
                    attribute: 1,
                    baseIndent: 1,
                    closeBracket: 0,
                    alignAttributesVertically: true,
                    ignores: [],
                },
            ],
            "vue/max-attributes-per-line": ["error", { singleline: 3, multiline: 1 }],
            "vue/html-closing-bracket-newline": [
                "error",
                { singleline: "never", multiline: "always" },
            ],
            "vue/html-closing-bracket-spacing": "error",
            "vue/no-undef-components": [
                "error",
                { ignorePatterns: ["^q-", "^Q", "^router-", "^Router"] },
            ],
            "prettier/prettier": ["error", prettierOptions],
        },
    },
    prettier,
];
