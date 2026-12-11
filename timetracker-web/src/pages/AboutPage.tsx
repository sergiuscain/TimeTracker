import { Code2, ExternalLink, Heart, Send } from "lucide-react";
import packageInfo from "../../package.json";
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card";

const linkClassName =
    "inline-flex items-center gap-2 rounded-md border border-border px-3 py-2 text-sm font-medium transition-colors hover:bg-muted";

export function AboutPage() {
    return (
        <div className="p-8 max-w-4xl mx-auto space-y-6">
            <h1 className="text-2xl font-semibold">О приложении</h1>

            <Card>
                <CardHeader>
                    <CardTitle>TimeTracker</CardTitle>
                    <CardDescription>Версия {packageInfo.version} · Windows</CardDescription>
                </CardHeader>
                <CardContent className="space-y-4">
                    <p className="text-sm text-muted-foreground">
                        TimeTracker помогает учитывать время, проведённое в приложениях и на сайтах.
                        Это проект с открытым исходным кодом, распространяемый по лицензии GPL-3.0.
                    </p>
                    <div className="flex flex-wrap gap-2">
                        <a
                            className={linkClassName}
                            href="https://github.com/sergiuscain/TimeTracker"
                            target="_blank"
                            rel="noreferrer"
                        >
                            <Code2 className="h-4 w-4" />
                            Репозиторий на GitHub
                            <ExternalLink className="h-3.5 w-3.5" />
                        </a>
                        <a
                            className={linkClassName}
                            href="https://t.me/Sergiuscain_Dev"
                            target="_blank"
                            rel="noreferrer"
                        >
                            <Send className="h-4 w-4" />
                            Telegram-канал автора
                            <ExternalLink className="h-3.5 w-3.5" />
                        </a>
                    </div>
                </CardContent>
            </Card>

            <Card>
                <CardHeader>
                    <CardTitle>Связаться с автором</CardTitle>
                    <CardDescription>
                        Вопросы о приложении, идеи и предложения по сотрудничеству
                    </CardDescription>
                </CardHeader>
                <CardContent className="space-y-3">
                    <p className="text-sm text-muted-foreground">
                        Напишите мне в Telegram. Я C# разработчик и открыт к предложениям о работе в IT.
                    </p>
                    <a
                        className={linkClassName}
                        href="https://t.me/sergiuscain"
                        target="_blank"
                        rel="noreferrer"
                    >
                        <Send className="h-4 w-4" />
                        Написать автору
                        <ExternalLink className="h-3.5 w-3.5" />
                    </a>
                </CardContent>
            </Card>

            <Card>
                <CardHeader>
                    <CardTitle className="flex items-center gap-2">
                        <Heart className="h-4 w-4 text-rose-500" />
                        Поддержать проект
                    </CardTitle>
                </CardHeader>
                <CardContent className="space-y-3">
                    <p className="text-sm text-muted-foreground">
                        Если TimeTracker вам нравится и оказался полезен, можно поддержать его развитие
                        донатом. Это необязательно — спасибо, что пользуетесь приложением.
                    </p>
                    <a
                        className={linkClassName}
                        href="https://boosty.to/sergiuscain"
                        target="_blank"
                        rel="noreferrer"
                    >
                        Поддержать на Boosty
                        <ExternalLink className="h-3.5 w-3.5" />
                    </a>
                </CardContent>
            </Card>
        </div>
    );
}
