# TimeTracker

Open-source трекер активности. Автоматически засчитывает время в группы
(«Программирование», «Игры») по запущенным процессам.

## Стек
- .NET 10, ASP.NET Core, EF Core, PostgreSQL
- WPF-клиент (в разработке)

## Запуск
1. PostgreSQL: `docker run -e POSTGRES_PASSWORD=postgres -p 5432:5432 postgres`
2. `dotnet run --project src/TimeTracker.Api`
3. Scalar: https://localhost:7099/scalar