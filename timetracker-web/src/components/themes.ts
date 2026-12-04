export const THEMES = [
  { id: "dark-blue", label: "Тёмно-синяя" },
  { id: "calm", label: "Спокойная" },
  { id: "warm", label: "Тёплая" },
  { id: "pastel", label: "Пастель" },
  { id: "dusk", label: "Сумерки" },
  { id: "dark-emerald", label: "Изумруд" },
  { id: "earth", label: "Земля" },
  { id: "harbor", label: "Гавань" },
  { id: "caramel", label: "Карамель" },
] as const;

export type ThemeName = (typeof THEMES)[number]["id"];