# TimeTracker

Open-source трекер активности. Автоматически засчитывает время в группы
(«Программирование», «Игры») по запущенным процессам.

## Стек
- .NET 10, ASP.NET Core, EF Core, PostgreSQL
- WPF-клиент (в разработке)

## Запуск
1) Вам нужна база данных PostgreSQL.
В Appsettings впишите свои данные строки подключения.
Api доступно по адресу: Scalar: https://localhost:7099/scalar
Чуть позже в докер закину всё это дело и компос файл сделаю для запуска всего вместе, включая фронт
https://github.com/sergiuscain/TimeTrackerReact
