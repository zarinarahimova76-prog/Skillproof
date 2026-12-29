using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SkillProof.Domain.Entities;
using SkillProof.Domain.Enums;

namespace SkillProof.Infrastructure.Persistence;

internal static partial class StarterCatalog
{
    private const string VacanciesAction = "catalog.external_vacancies_added.2026-12-29";
    internal const string ExternalCompanyName = "Вакансии с других сайтов";

    /// <summary>
    /// Объявление с другого сайта. Описание — краткий пересказ, а не копия; телефонов и имён в нём нет.
    /// Posted — примерная дата: сайт показывает её словами («неделю назад»).
    /// </summary>
    internal sealed record ExternalVacancy(
        string Title, string Employer, string Location, SeniorityLevel Seniority, string Profession, DateOnly Posted, string Url,
        string Description, string Requirements, string[] Skills,
        int? SalaryMin = null, int? SalaryMax = null, WorkFormat Format = WorkFormat.Office, EmploymentType Employment = EmploymentType.FullTime);

    private static async Task AddVacanciesAsync(AppDbContext db, UserManager<ApplicationUser> users, ILogger logger, CancellationToken ct)
    {
        if (await db.AuditLogs.AnyAsync(a => a.Action == VacanciesAction, ct)) return;
        var author = await EnsureAuthorAsync(users, logger);
        if (author is null) return;

        // Работодатели не регистрировались на сайте, поэтому компаний с их именами не создаём: все объявления в одной общей записи.
        var company = await db.Companies.FirstOrDefaultAsync(c => c.Name == ExternalCompanyName && c.CreatedByUserId == author.Id, ct);
        if (company is null)
            db.Companies.Add(company = new Company
            {
                Name = ExternalCompanyName, CreatedByUserId = author.Id,
                Description = "Объявления, которые команда SkillProof нашла на открытых сайтах с вакансиями. Работодатели из этих объявлений не зарегистрированы на SkillProof."
            });

        var skills = await db.Skills.ToListAsync(ct);
        var professions = await db.Professions.ToListAsync(ct);
        foreach (var v in ExternalVacancies)
        {
            var vacancy = new Vacancy
            {
                Company = company, CreatedByUserId = author.Id, Title = v.Title, EmployerName = v.Employer, Location = v.Location,
                Seniority = v.Seniority, WorkFormat = v.Format, EmploymentType = v.Employment,
                Profession = professions.Find(p => Same(p.Name, v.Profession)),
                Description = v.Description, Requirements = v.Requirements,
                SalaryMin = v.SalaryMin, SalaryMax = v.SalaryMax, SalaryCurrency = v.SalaryMin is null && v.SalaryMax is null ? null : "TJS",
                SourceName = "Somon.tj", SourceUrl = v.Url,
                Status = VacancyStatus.Published, PublishedAt = v.Posted.ToDateTime(new TimeOnly(6, 0), DateTimeKind.Utc)
            };
            foreach (var skill in v.Skills.Select(n => skills.Find(s => Same(s.Name, n))).OfType<Skill>())
                vacancy.Skills.Add(new VacancySkill { Skill = skill });
            db.Vacancies.Add(vacancy);
        }
        db.AuditLogs.Add(new AuditLog { Action = VacanciesAction, EntityType = nameof(Vacancy), Details = $"Vacancies: {ExternalVacancies.Length}", CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync(ct);
        logger.LogInformation("Starter catalog: {Count} external vacancies added.", ExternalVacancies.Length);
    }

    internal static readonly ExternalVacancy[] ExternalVacancies =
    [
        new("Junior / Middle .NET-разработчик", "Банк «Имон Интернешнл»", "Душанбе", SeniorityLevel.Junior, ".NET-разработчик", new(2026, 12, 29),
            "https://somon.tj/adv/17596911_junior-middle-net-razrabotchik-g-dushanbe/",
            "Команда мобильного кошелька банка ищет разработчика серверной части. Предстоит развивать сервисы и API на C#, подключать платёжных партнёров, разбирать ошибки по журналам и писать тесты.",
            "Опыт от 1 года, основы C# и ASP.NET Core, понимание REST API, базовый SQL, Git.",
            ["C#", ".NET", "SQL", "REST API"]),
        new("Middle C#-разработчик", "Fintech Stan", "Худжанд", SeniorityLevel.Middle, ".NET-разработчик", new(2026, 12, 25),
            "https://somon.tj/adv/16715713_middle-c-sharp-razrabotchik/",
            "Компания делает программы для финансовых организаций. Нужно проектировать и поддерживать веб-сервисы, ускорять существующие решения, проверять код младших коллег.",
            "Коммерческий опыт на C# и .NET от 1 года, Entity Framework Core и сложные запросы SQL, REST API, асинхронный код, модульные и интеграционные тесты.",
            ["C#", ".NET", "SQL", "REST API"]),
        new("Middle Backend-разработчик (Python или Node.js)", "SORBOX", "Душанбе", SeniorityLevel.Middle, "Backend-разработчик", new(2026, 12, 15),
            "https://somon.tj/adv/17539525_middle-backend-razrabotchik-python-node-js/",
            "Компания развивает финансовые сервисы и доставку еды. Задачи: серверная часть на Python (FastAPI) или Node.js, API и связь с платёжными системами, работа с PostgreSQL и Redis.",
            "Опыт от 3 лет, уверенный Python или Node.js (достаточно одного), SQL и проектирование баз, Git, Linux, Docker.",
            ["Python", "REST API", "SQL"], 6000, 12000),
        new("Backend-разработчик Go", "AG Management", "Душанбе", SeniorityLevel.Junior, "Backend-разработчик", new(2026, 12, 22),
            "https://somon.tj/adv/17848340_programmist-backend-go/",
            "Управляющая компания автоматизирует работу своих предприятий. Предстоит писать внутренние сервисы на Go, описывать API, переносить логику со старого кода на PHP и настраивать серверы Linux.",
            "Опыт на Go от 1 года или сильная база в другом серверном языке, SQL, REST API, права доступа, Linux и Git.",
            ["REST API", "SQL"]),
        new("Middle Frontend-разработчик (React)", "Fintech Stan", "Худжанд", SeniorityLevel.Middle, "Frontend-разработчик", new(2026, 12, 25),
            "https://somon.tj/adv/16715276_middle-frontend-razrabotchik/",
            "Развитие большого корпоративного веб-приложения: сложные экраны, скорость работы, дизайн-система, проверка кода и помощь младшим коллегам.",
            "Коммерческий опыт с React от 3 лет, уверенный TypeScript, HTML и CSS, Redux, работа с REST или GraphQL. Высшее образование в области IT.",
            ["React", "JavaScript", "HTML и CSS", "REST API"]),
        new("Frontend-разработчик Vue.js / Nuxt.js", "Avera inc", "Душанбе", SeniorityLevel.Junior, "Frontend-разработчик", new(2026, 12, 25),
            "https://somon.tj/adv/17839027_frontend-razrabotchik-vue-js-nuxt-js/",
            "Компания выпускает программы для автоматизации бизнеса. Нужно создавать веб-приложения на Vue.js и Nuxt.js, подключать их к REST API и применять в работе ИИ-инструменты.",
            "Коммерческий опыт от 1 года, Vue.js, Nuxt.js, TypeScript, HTML, CSS, Git, готовые проекты. Остальные условия работодателя смотрите в объявлении.",
            ["JavaScript", "HTML и CSS", "REST API"], 2000, 3000),
        new("Full-Stack Engineer", "AYON Smart Solution", "Душанбе", SeniorityLevel.Senior, "Frontend-разработчик", new(2026, 12, 15),
            "https://somon.tj/adv/17163978_full-stack-engineer/",
            "Разработка продукта целиком: интерфейсы на React и TypeScript, серверная часть на Node.js, база данных, вход и роли пользователей, подключение внешних сервисов.",
            "Опыт от 5 лет, JavaScript и TypeScript, React, Node.js, REST или GraphQL, PostgreSQL, адаптивная вёрстка, Git.",
            ["React", "JavaScript", "REST API", "SQL", "HTML и CSS"]),
        new("AI Engineer", "AYON Smart Solution", "Душанбе", SeniorityLevel.Senior, "Python-разработчик", new(2026, 12, 15),
            "https://somon.tj/adv/17183054_ai-engineer/",
            "Встраивание ИИ в продукты компании: подключение языковых моделей по API, помощники для автоматизации задач, поиск по документам, оценка качества ответов.",
            "Опыт от 5 лет, Python или TypeScript, работа с API языковых моделей, опыт внедрения ИИ в настоящие приложения.",
            ["Python", "REST API"]),
        new("QA Tester, стажировка", "Brooklyn Academy", "Худжанд", SeniorityLevel.Intern, "Тестировщик", new(2026, 12, 27),
            "https://somon.tj/adv/17263102_stazhirovka-qa-tester-testirovshchik/",
            "Стажировка без оплаты на 2 месяца, 20 часов в неделю, набор идёт до января 2027. Стажёр проверяет веб-приложения, описывает ошибки и составляет тест-кейсы вместе с наставником. В конце выдают сертификат.",
            "Опыт не нужен. Важны внимательность, логика и желание учиться, знание основ тестирования будет плюсом.",
            ["Тестирование ПО"], Format: WorkFormat.Hybrid, Employment: EmploymentType.Internship),
        new("Специалист по тестированию и анализу коммерческих инициатив", "ООО «ТАКОМ» (ZET-MOBILE)", "Душанбе", SeniorityLevel.Junior, "Тестировщик", new(2026, 12, 22),
            "https://somon.tj/adv/17839270_spetsialist-po-testirovaniiu-i-analizu-kommercheskikh-initsiativ/",
            "Мобильный оператор ищет специалиста, который проверяет новые тарифы, услуги и обновления систем: составляет планы и чек-листы, передаёт найденные ошибки разработчикам, участвует в бизнес-анализе.",
            "Опыт от 1 года. Полный список требований смотрите в объявлении.",
            ["Тестирование ПО", "Анализ данных"]),
        new("UX/UI-дизайнер", "Банк «Имон Интернешнл»", "Душанбе", SeniorityLevel.Middle, "UX/UI-дизайнер", new(2026, 12, 22),
            "https://somon.tj/adv/17847481_ux-ui-dizainer-g-dushanbe/",
            "Дизайн цифровых продуктов банка: сценарии, прототипы и экраны для сайта и приложений, интервью и проверки с пользователями, развитие дизайн-системы, короткие тексты интерфейса.",
            "Опыт от 2 лет, портфолио из 2–3 работ (хотя бы одна запущена), уверенная Figma, правила iOS и Material Design, русский язык; для работы с текстами нужен таджикский.",
            ["UX-дизайн"]),
        new("Системный аналитик / бизнес-аналитик", "ООО «НавТех»", "Душанбе", SeniorityLevel.Middle, "Аналитик данных", new(2026, 12, 22),
            "https://somon.tj/adv/16754352_business-analyst/",
            "Работа над большими цифровыми системами для банков и связи: изучение процессов организаций, схемы BPMN, требования и пользовательские истории, описание связей с другими системами.",
            "Опыт бизнес-анализа в IT от 3 лет, BPMN 2.0, SQL для анализа, свободные таджикский и русский языки.",
            ["Анализ данных", "SQL"]),
        new("Коммерческий аналитик", "ООО «Баракат»", "Душанбе", SeniorityLevel.Middle, "Аналитик данных", new(2026, 12, 25),
            "https://somon.tj/adv/17869857_analitik/",
            "Анализ продаж, прибыли и цен производственной компании, отчёты для руководства, изучение рынка и конкурентов, прогноз продаж и советы по их росту.",
            "Опыт от 3 лет, высшее образование в экономике, финансах, математике или аналитике, уверенный Excel; Power BI будет плюсом.",
            ["Анализ данных"]),
        new("Аналитик продаж и логистики", "ООО «Озода Косметикс»", "Бободжон Гафуров", SeniorityLevel.Junior, "Аналитик данных", new(2026, 12, 29),
            "https://somon.tj/adv/17897802_analitik/",
            "Производитель бытовой химии и косметики ищет аналитика: продажи по регионам и товарам, остатки на складах, прогноз спроса, оценка акций и затрат на доставку. График 6/1.",
            "Опыт от 1 года в торговле или производстве, высшее образование, уверенный Excel (сводные таблицы, поиск по таблицам), знание 1С.",
            ["Анализ данных"]),
        new("SMM-менеджер / контент-мейкер", "ООО «Хотам Тичорат»", "Душанбе", SeniorityLevel.Middle, "Копирайтер", new(2026, 12, 22),
            "https://somon.tj/adv/17814926_smm-menedzher-kontent-meiker/",
            "Торговая компания ищет человека, который ведёт её страницы: план публикаций, рекламные тексты и сценарии, съёмка и монтаж роликов, анализ результатов.",
            "Опыт в SMM от 3 лет, съёмка и монтаж, CapCut, Canva или Photoshop, русский и таджикский языки.",
            ["Копирайтинг"]),
        new("Специалист колл-центра", "LOLC Молия", "Душанбе", SeniorityLevel.Junior, "Специалист поддержки", new(2026, 12, 29),
            "https://somon.tj/adv/16871829_mutakhassisi-koll-tsentr-spetsialist-koll-tsentra/",
            "Международная финансовая организация ищет сотрудника, который принимает звонки, консультирует клиентов, оформляет заявки и помогает решать вопросы вместе с другими отделами.",
            "Подойдёт и без опыта. Таджикский и русский языки, грамотная речь, уверенная работа с компьютером, внимательность.",
            ["Работа с клиентами"]),
        new("Специалист колл-центра: звонки и чаты", "МегаФон Таджикистан", "Душанбе", SeniorityLevel.Junior, "Специалист поддержки", new(2026, 12, 1),
            "https://somon.tj/adv/16365513_onlain-konsultant-v-koll-tsentr/",
            "Мобильный оператор ищет сотрудников для ответов на звонки и сообщения: консультации абонентов, подключение услуг, подбор решений. Работа посменная, обучение и стажировка оплачиваются.",
            "Подойдёт и без опыта. Заочное обучение или выпускной курс, грамотные русский и таджикский, готовность к вечерним сменам, спокойствие в трудных разговорах.",
            ["Работа с клиентами", "Копирайтинг"])
    ];
}
