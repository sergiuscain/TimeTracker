import { createContext, useContext, useEffect, useState } from "react";
import { THEMES, type ThemeName } from "./themes";


type ThemeContextType = {
  theme: ThemeName;
  setTheme: (theme: ThemeName) => void;
};

const ThemeContext = createContext<ThemeContextType>({
    theme: "midnight",
    setTheme: () => { },
});

export function ThemeProvider({ children }: { children: React.ReactNode }) {
  const [theme, setTheme] = useState<ThemeName>(() => {
  const saved = localStorage.getItem("app-color-theme") as ThemeName | null;
  const valid = THEMES.some((t) => t.id === saved);
      return valid && saved ? saved : "midnight";
});

  useEffect(() => {
    document.documentElement.setAttribute("data-theme", theme);
    localStorage.setItem("app-color-theme", theme);
  }, [theme]);

  return (
    <ThemeContext.Provider value={{ theme, setTheme }}>
      {children}
    </ThemeContext.Provider>
  );
}

export function useTheme() {
  return useContext(ThemeContext);
}