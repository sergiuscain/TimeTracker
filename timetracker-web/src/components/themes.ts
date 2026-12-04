export const THEMES = [
    { id: "midnight", label: "Midnight" },
    { id: "dracula", label: "Dracula" },
    { id: "tokyo", label: "Tokyo" },
    { id: "monokai", label: "Monokai" },
    { id: "gruvbox", label: "Gruvbox" },
    { id: "synthwave", label: "Synthwave" },
    { id: "nord", label: "Nord" },
    { id: "paper", label: "Paper" },
    { id: "ivory", label: "Ivory" },
] as const;

export type ThemeName = (typeof THEMES)[number]["id"];