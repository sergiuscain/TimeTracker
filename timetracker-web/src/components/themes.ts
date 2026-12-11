export const THEMES = [
    { id: "graphite", label: "Графит" },
    { id: "aurora", label: "Северное сияние" },
    { id: "amethyst", label: "Аметист" },
    { id: "cloud", label: "Облако" },
    { id: "sand", label: "Песок" },
] as const;

export type ThemeName = (typeof THEMES)[number]["id"];
