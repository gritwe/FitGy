# FitGy. Серверная часть и программа подготовки к защите

## 1. Состояние проекта и границы анализа

Снимок сделан 30.11.2026 на ветке `clean`, коммит `76366d74fe709eddd64876496fee1bcf324ddc6a` («Работа с dto»). Перед анализом и перед размещением документа отдельно проверяется состояние рабочей копии. При исходной проверке индекс и рабочее дерево были чистыми. Пути в документе указаны относительно Git-корня `D:/Microservices/FitGy`. Сам документ предназначен для каталога `FitGy/` рядом с `FitGy.csproj`, по адресу проекта из задания.

| Что посчитано | Результат и правило |
|---|---|
| Изученные файлы | 233. Исходники C# приложения, тестов и миграций, 2 файла проектов, решение, 3 файла конфигурации запуска, 2 файла HTTP-запросов и серверный JSON каталога объектов. |
| Модели FitGy | **28** классов в `FitGy/Models`, включая `User`. Identity добавляет 6 своих типов, помимо наследника `IdentityUser`. |
| Контроллеры | **33** класса, обнаруженные в сборке через ASP.NET Core MVC. |
| API | **149** разных методов контроллеров для `/api/...`, **150** сочетаний HTTP-метода и маршрута. У `GetCandidates` два маршрута. Плюс 1 действие контроллера выдаёт защищённый HTML и 1 minimal endpoint обслуживает переходы по почтовым ссылкам. |
| Сервисы и вспомогательные классы | **21** прикладной сервис в DI (17 scoped, 4 singleton), отдельно scoped-контекст и инфраструктура Identity. Ещё **6** вспомогательных классов в `Services` без отдельной DI-регистрации: `DishClassification`, `MealPlanResponseService`, `MealSnapshotService`, `NutritionReportService`, `WorkoutPlanBuilder`, `WorkoutProgramPeriod`. Вместе **27** основных типов в `Services`. Всего **11** вспомогательных классов при добавлении `MealAccess`, `WorkoutLocks`, `MuscleModelCatalog`, `AccountEmailOptions` и `FitGyDbContext`. Служебные исключения, записи-проекции и enum в этот счётчик не входят, их объявления приведены в матрице. |
| DTO | **50 именованных типов** в 26 файлах `FitGy/DTOs`. Сервисные и утилитарные типы данных объявлены рядом с логикой и приведены отдельно по файлам. У анонимных JSON-проекций собственных объявлений DTO нет. |
| Таблицы EF Core | **34** уникальные таблицы текущей модели Npgsql, из них 27 доменных и 7 Identity. Сверены с именами в snapshot. Служебная таблица хранения применённых миграций относится к механизму миграций. |
| Миграции | **46** пар `Up/Down` и `.Designer.cs`, плюс 1 снимок. Реестр миграций ниже. |
| Сценарии, программа и покрытие | **161** сценариев по правилу реестра. **8 этапов, 33 уроков**. **9 199 из 9 199 непустых строк рукописного C# приложения и тестов** находятся в файлах с назначенными учебными сценариями: 131/131 файлов, 100% файлового покрытия по строкам. Метрика показывает наличие файла и методов в программе. Выполнение строк измерением не проводилось. |

### 1.1. Как проверена база доказательств

- Статически прочитаны исходники с рабочей копии. Дополнительно C#-анализатор извлёк реальные определения типов, методов, параметры и вызовы. Отдельный запуск на временной копии извлёк MVC endpoint-метаданные и таблицы `DbContext.Model` без запуска HTTP-сервера или подключения к PostgreSQL. Модель отражает состояние кода и snapshot, состояние развёрнутой БД не проверялось.
- NUnit во временной копии на .NET SDK 10.0.401: **53 пройдено, 0 ошибок, 3 пропущено из 56**. Пропуски — три параметризации `BalancedMenuTests.RealCatalogProducesVariedTwentyEightDayMenu`, требующие `FITGY_CATALOG_TEST_CONNECTION`. Компилятор выдал предупреждение CS8981 для имени `ddrainingettings`. Живые SMTP, роли и данные рабочей БД, миграции на сервере, интеграционные HTTP-запросы и конкурирующие транзакции не запускались.
- Учебные часы включают практику и самопроверку. Они распределены по урокам; число часов в строке сценария относится к общему уроку, поэтому повторяющиеся часы сценариев не складываются.

## 2. Архитектура, обязанности и фактические границы функций

FitGy — модульный по предметным областям серверный монолит. В решении один веб-проект ASP.NET Core и отдельный проект тестов. Модули питания, тренировок, аккаунта и прогресса делят `FitGyDbContext` и приложение. Контроллеры выполняют привязку и проверки, а сложные алгоритмы вынесены в сервисы и построители. Для простых запросов контроллер напрямую использует EF Core. В моделях FitGy связи задаются скалярными FK и Fluent API. Переходы между сущностями явно выражены запросами `join`, `Any`, `Contains` и вложенными `Select`. SQL используется точечно для PostgreSQL UPSERT, advisory locks и `FOR UPDATE`.

```mermaid
flowchart LR
    Req["HTTP-запрос"] --> MW["HTTPS, routing, authentication, authorization"]
    MW --> Api["MVC: binding, фильтры, контроллер"]
    Api --> Id["Identity: UserManager, SignInManager"]
    Api --> Sv["Прикладные сервисы и расчёты"]
    Api --> EF["FitGyDbContext"]
    Id --> EF
    Sv --> EF
    EF --> PG["PostgreSQL"]
    Id -. "токены выдаёт Identity" .-> Mail["AccountEmail: SMTP"]
    Api --> J["HTTP-результат и DTO"]
```

```mermaid
erDiagram
    AspNetUsers ||--o| ProfileUsers : UserId
    AspNetUsers ||--o| NutritionSettings : UserId
    AspNetUsers ||--o| TrainingSettings : UserId
    AspNetUsers ||--o{ BodyMeasurements : UserId
    AspNetUsers o|--o{ MealPlans : UserId
    MealPlans ||--o{ Meals : MealPlanId
    Meals ||--o{ MealItems : MealId
    MealItems ||--o{ MealItemIngredients : MealItemId
    Recepts o|--o{ MealItems : ReceptId
    ProductFoods o|--o{ MealItems : ProductFoodId
    Recepts ||--o{ RecipeIngredients : ReceptId
    ProductFoods o|--o{ RecipeIngredients : ProductFoodId
    ProductFoods ||--o{ ProductUnitConversions : ProductFoodId
    AspNetUsers o|--o{ WorkoutPrograms : UserId
    WorkoutPrograms ||--o{ Workouts : WorkoutProgramId
    Workouts ||--o{ PlanWorkouts : WorkoutId
    Workouts ||--o| WorkoutSessions : WorkoutId
    Workouts ||--o{ WorkoutResults : WorkoutId
    WorkoutSessions o|--o{ WorkoutResults : WorkoutSessionId
    WorkoutResults ||--o{ WorkoutSets : WorkoutResultId
    Exercises ||--o{ PlanWorkouts : ExerciseId
    Exercises ||--o{ WorkoutResults : ExerciseId
    Exercises ||--o{ ExerciseMuscles : ExerciseId
    Exercises ||--o{ ExerciseEquipments : ExerciseId
    Equipment ||--o{ ExerciseEquipments : EquipmentId
    MuscleGroups ||--o{ Muscles : MuscleGroupId
    Muscles ||--o{ ExerciseMuscles : MuscleId
    Muscles ||--o{ MuscleModelMappings : MuscleId
    AspNetUsers ||--o{ WorkoutTemplates : UserId
    WorkoutTemplates ||--o{ WorkoutTemplateExercises : WorkoutTemplateId
    Exercises ||--o{ WorkoutTemplateExercises : ExerciseId
```

Здесь `MealItemIngredient.ProductId` — ID в снимке; отдельного FK на `ProductFoods` для него в актуальной модели нет. Массивы ID в анкетах также проверяет код. Детальная таблица PK/FK и поведения удаления приведена ниже. Поля в разделе сценариев отсылают к этим моделям и реальным таблицам.

```mermaid
flowchart TB
    N["Питание: User + ProfileUser + анкета"] --> T["TryCalculate"]
    T --> C["Рецепты + ингредиенты + конвертация"]
    C --> B["MealPlanBuilder.Build"]
    B --> S["План, приёмы, блюда, снимки"]
    S --> NR["Чтение, редактирование, покупки и прогресс"]
    W["Тренировки: анкета + справочник"] --> P["Schedule + GetCandidatesAsync"]
    P --> WB["WorkoutPlanBuilder.Build + For"]
    WB --> WP["Программа, тренировки, строки плана"]
    WP --> WS["Сессия: ordinary / live / quick"]
    WS --> WR["Подходы, результаты, прогрессия и статистика"]
    NR --> D["Dashboard"]
    WR --> D
```

### 2.1. Состояние подсистем

| Подсистема | Что подтверждено | Ограничения и следы предыдущих реализаций |
|---|---|---|
| Аккаунт и доступ | Регистрация Client, cookie-вход/выход, principal, CSRF, запрос и подтверждение почты, восстановление пароля и смена почты, админский список и блокировка. | Почтовая цепочка зависит от внешней конфигурации SMTP. `SignIn.RequireConfirmedEmail` в `Program.cs` не включён. Регистрация сама письма не отправляет. Отдельных маршрутов смены пароля при известном старом, смены роли и развёртывания начальных ролей в приложении нет. `Client` должен существовать для успешной регистрации. |
| Профиль | Раздельная запись `User` и `ProfileUser`, чтение профиля с питанием. | Частота из отдельной анкеты имеет приоритет при наличии. Замеры тела не заменяют вес профиля. |
| Каталог питания | Поиск, подсказки, продуктовый CRUD, чтение/редактирование/удаление рецептов, состав, сопоставление и вычисление КБЖУ. | У рецептов нет POST. Коэффициенты декларируются моделью и используются, отдельного API их ведения и серверного импорта двух корневых JSON не найдено. Исторические `RecipePlanningReviews` и расчётные метаданные удалены миграциями. |
| Личный рацион | Параметры, расчёт нормы, фильтр рецептов, подбор меню, записи/снимки, отметки, правки, покупки JSON/CSV, статистика плана и диапазона. | Возможны частичный расчёт карточки, неизвестные старые снимки и предупреждения об отклонении меню. Масса порции расчётная. Личные запасы представлены исторической миграцией `AddPersonalPantry`, текущего CLR-типа, API и вызовов бизнес-логики запасов нет. Физическое наличие таблицы зависит от БД и её миграций. Отдельного CRUD для самих `Meals` нет, приёмы создаёт генератор. |
| Справочники тренировок | Мышцы, группы, оборудование, упражнения, поиск, серверная привязка имён объектов 3D к мышцам. | Сервер читает JSON каталога и хранит маппинги, расчёта персональной геометрии тела нет. |
| Программы и планы | Анкета, календарь, CRUD, генерация, правки и перенос, поиск пропусков, шаблоны и их применение. | `WorkoutProgressionService` даёт рекомендации чтением; отдельного автоматического обновления нагрузок по истории нет. Доступный инвентарь и требования по паттернам могут сократить набор упражнений. |
| Выполнение тренировок | Обычная и интерактивная сессии, подмена, таймер, пауза, подходы, два варианта детального завершения, быстрая отметка и её отмена, чтение результатов. | Есть несколько API-путей с разными проверками, работающих с общей схемой. Оба Detailed-финиша не требуют обязательного наличия подходов. Пакетное обновление, upsert одного подхода и быстрая отметка имеют различные семантики. |
| Прогресс и сводка | Замеры, вес, история и показатели тренировок и питания, рекорды, тренды, незавершённые и ближайшие занятия. | Нет измерения состава тела по изображению и отдельной синхронизации со сторонними трекерами. Некоторые записи старого формата не участвуют в расчётах, которым нужны завершённые подходы с Detailed-сессией. |
| Инфраструктура | CSRF, `[Authorize]`, проверка владельца, индексы, чек-ограничения, транзакции, SQL-блокировки, исключения с HTTP-статусами. | В pipeline отсутствуют rate limiting и глобальный middleware обработки исключений приложения. Нет общей схемы optimistic concurrency для всех доменных таблиц. Проверки e-mail, SMTP, интеграционный набор HTTP и реальные гонки покрыты не полностью. |

### 2.2. Границы статического вывода и доказуемо лишние определения

- В исходниках приложения и тестов нет вызовов перегрузок `WorkoutCalendarService.Preview(DateOnly, TrainingSettings)`, `WorkoutCalendarService.FromSavedProgram(DateOnly, IReadOnlyList<Workout>)` и `WorkoutSchedulingService.Schedule(DateOnly, IReadOnlyCollection<int>)`. Контроллеры и основные сервисы используют перегрузки с числом недель либо датой окончания. Здесь речь только о вызовах из данного решения. Применяемые перегрузки входят в урок 5.3.
- `using Microsoft.AspNetCore.RateLimiting` в `AccountRecoveryController.cs` не подключает защиту. Роль `Admin` и `Client` могут существовать во внешней БД, этого из репозитория установить нельзя.
- DTO, поля и методы, которые используются в projections, сериализации или EF conventions, нельзя считать лишними по одному текстовому совпадению. Среди входящих в текущие доменные модели и DI-сервисы полностью неиспользуемый класс по проверенным вызовам не установлен. Старые классы миграций используются инструментами EF; исторические названия в `.http` и миграциях сами по себе не образуют действующих API.
- Для защиты важно сравнить границы блокировок: правки приёма используют `pg_advisory_xact_lock`, замена пересекающегося плана берёт блокировку строк `Meals FOR UPDATE`, а генерация сериализуется advisory lock пользователя. Это разные механизмы. Код сам по себе не доказывает общий инвариант при любой гонке. Сходным образом cookie, security stamp, проверка роли и фильтр владельца отвечают за разные участки пути запроса.

## 3. Учебный реестр сценариев

Один сценарий на метод контроллера, даже если он обслуживает два маршрута. Дополнительно в реестре есть minimal endpoint и 10 самостоятельных внутренних потоков без отдельного API. Действия CRUD перечислены отдельно, общая реализация разобрана в одном уроке. Доступ «открытый» относится к аутентификации. Для небезопасных запросов продолжает действовать глобальный CSRF-фильтр. Временная сложность указана как сложность изучения, часы разделяются между всеми действиями урока.


| № | Сценарий | HTTP и маршрут | Точка входа | Урок | Сложность / часы урока |
| --- | --- | --- | --- | --- | --- |
| [S001](#s001) | Запуск и конвейер запроса | Внутренний поток | [Program.cs](../FitGy/Program.cs) | 1.1 | базовая / 3 ч |
| [S002](#s002) | Серверная обработка перехода по почтовой ссылке | `GET /account/{action}` | [Program.cs](../FitGy/Program.cs) | 1.1 | базовая / 3 ч |
| [S003](#s003) | Защищённая выдача страницы администратора | `GET /html/admin.html` | [AdminController.Page](../FitGy/Controllers/AdminController.cs#L18) | 1.1 | базовая / 3 ч |
| [S004](#s004) | Построение EF-модели и жизненный цикл миграций | Внутренний поток | [FitGyDbContext.cs](../FitGy/Data/FitGyDbContext.cs) | 1.2 | высокая / 5 ч |
| [S005](#s005) | Сквозные проверки владельца и блокировки | Внутренний поток | [MealAccess.cs](../FitGy/Data/MealAccess.cs) | 1.3 | средняя / 3 ч |
| [S006](#s006) | Выдача токена CSRF | `GET /api/auth/csrf-token` | [AuthController.GetCsrfToken](../FitGy/Controllers/AuthController.cs#L137) | 1.3 | средняя / 3 ч |
| [S007](#s007) | Регистрация пользователя | `POST /api/auth/register` | [AuthController.Register](../FitGy/Controllers/AuthController.cs#L32) | 2.1 | базовая / 3 ч |
| [S008](#s008) | Вход по логину и паролю | `POST /api/auth/login` | [AuthController.Login](../FitGy/Controllers/AuthController.cs#L85) | 2.1 | базовая / 3 ч |
| [S009](#s009) | Выход из учётной записи | `POST /api/auth/logout` | [AuthController.Logout](../FitGy/Controllers/AuthController.cs#L114) | 2.1 | базовая / 3 ч |
| [S010](#s010) | Сведения об авторизованном пользователе | `GET /api/auth/me` | [AuthController.Me](../FitGy/Controllers/AuthController.cs#L126) | 2.1 | базовая / 3 ч |
| [S011](#s011) | Запрос ссылки подтверждения почты | `POST /api/auth/request-email-confirmation` | [AccountRecoveryController.RequestEmailConfirmation](../FitGy/Controllers/AccountRecoveryController.cs#L22) | 2.2 | средняя / 4 ч |
| [S012](#s012) | Запрос ссылки восстановления пароля | `POST /api/auth/forgot-password` | [AccountRecoveryController.ForgotPassword](../FitGy/Controllers/AccountRecoveryController.cs#L26) | 2.2 | средняя / 4 ч |
| [S013](#s013) | Подтверждение почты токеном | `POST /api/auth/confirm-email` | [AccountRecoveryController.ConfirmEmail](../FitGy/Controllers/AccountRecoveryController.cs#L30) | 2.2 | средняя / 4 ч |
| [S014](#s014) | Восстановление пароля токеном | `POST /api/auth/reset-password` | [AccountRecoveryController.ResetPassword](../FitGy/Controllers/AccountRecoveryController.cs#L40) | 2.2 | средняя / 4 ч |
| [S015](#s015) | Запрос ссылки для нового адреса | `POST /api/auth/request-email-change` | [AccountRecoveryController.RequestEmailChange](../FitGy/Controllers/AccountRecoveryController.cs#L65) | 2.2 | средняя / 4 ч |
| [S016](#s016) | Подтверждение нового адреса | `POST /api/auth/change-email` | [AccountRecoveryController.ChangeEmail](../FitGy/Controllers/AccountRecoveryController.cs#L94) | 2.2 | средняя / 4 ч |
| [S017](#s017) | Объединённое чтение профиля и аккаунта | `GET /api/profile/me` | [ProfileController.GetMyProfile](../FitGy/Controllers/ProfileController.cs#L29) | 2.3 | базовая / 3 ч |
| [S018](#s018) | Первичное заполнение профиля | `POST /api/profile` | [ProfileController.CreateProfile](../FitGy/Controllers/ProfileController.cs#L78) | 2.3 | базовая / 3 ч |
| [S019](#s019) | Редактирование физических и тренировочных параметров профиля | `PUT /api/profile` | [ProfileController.UpdateProfile](../FitGy/Controllers/ProfileController.cs#L126) | 2.3 | базовая / 3 ч |
| [S020](#s020) | Редактирование персональных данных аккаунта | `PUT /api/profile/personal` | [ProfileController.UpdatePersonalDetails](../FitGy/Controllers/ProfileController.cs#L169) | 2.3 | базовая / 3 ч |
| [S021](#s021) | Поиск и список пользователей с ролями | `GET /api/admin/users` | [AdminController.ListUsers](../FitGy/Controllers/AdminController.cs#L25) | 2.4 | средняя / 2 ч |
| [S022](#s022) | Блокировка и разблокировка пользователя | `PUT /api/admin/users/{id}/access` | [AdminController.SetAccess](../FitGy/Controllers/AdminController.cs#L50) | 2.4 | средняя / 2 ч |
| [S023](#s023) | Чтение продуктов | `GET /api/product-foods` | [ProductFoodsController.GetProductFoods](../FitGy/Controllers/NutritionController/ProductFoodsController.cs#L23) | 3.1 | базовая / 3 ч |
| [S024](#s024) | Поисковые подсказки по продуктам | `GET /api/product-foods/suggestions` | [ProductFoodsController.GetSuggestions](../FitGy/Controllers/NutritionController/ProductFoodsController.cs#L41) | 3.1 | базовая / 3 ч |
| [S025](#s025) | Список категорий продуктов | `GET /api/product-foods/categories` | [ProductFoodsController.GetCategories](../FitGy/Controllers/NutritionController/ProductFoodsController.cs#L71) | 3.1 | базовая / 3 ч |
| [S026](#s026) | Чтение продукта | `GET /api/product-foods/{id:int}` | [ProductFoodsController.GetProductFoodById](../FitGy/Controllers/NutritionController/ProductFoodsController.cs#L76) | 3.1 | базовая / 3 ч |
| [S027](#s027) | Создание продукта | `POST /api/product-foods` | [ProductFoodsController.CreateProductFood](../FitGy/Controllers/NutritionController/ProductFoodsController.cs#L92) | 3.1 | базовая / 3 ч |
| [S028](#s028) | Изменение продукта | `PUT /api/product-foods/{id:int}` | [ProductFoodsController.UpdateProductFood](../FitGy/Controllers/NutritionController/ProductFoodsController.cs#L117) | 3.1 | базовая / 3 ч |
| [S029](#s029) | Удаление продукта | `DELETE /api/product-foods/{id:int}` | [ProductFoodsController.DeleteProductFood](../FitGy/Controllers/NutritionController/ProductFoodsController.cs#L143) | 3.1 | базовая / 3 ч |
| [S030](#s030) | Чтение рецептов | `GET /api/recepts` | [ReceptsController.GetRecepts](../FitGy/Controllers/NutritionController/ReceptsController.cs#L28) | 3.2 | средняя / 3 ч |
| [S031](#s031) | Чтение рецепта | `GET /api/recepts/{id:int}` | [ReceptsController.GetReceptById](../FitGy/Controllers/NutritionController/ReceptsController.cs#L50) | 3.2 | средняя / 3 ч |
| [S032](#s032) | Изменение рецепта | `PUT /api/recepts/{id:int}` | [ReceptsController.UpdateRecept](../FitGy/Controllers/NutritionController/ReceptsController.cs#L143) | 3.2 | средняя / 3 ч |
| [S033](#s033) | Удаление рецепта | `DELETE /api/recepts/{id:int}` | [ReceptsController.DeleteRecept](../FitGy/Controllers/NutritionController/ReceptsController.cs#L168) | 3.2 | средняя / 3 ч |
| [S034](#s034) | Перевод диапазона ингредиента в граммы | Внутренний поток | [IngredientWeightService.cs](../FitGy/Services/NutritionService/IngredientWeightService.cs) | 3.3 | средняя / 4 ч |
| [S035](#s035) | Пересчёт пищевой ценности рецепта | `GET /api/recepts/{id:int}/nutrition` | [ReceptsController.GetRecipeNutrition](../FitGy/Controllers/NutritionController/ReceptsController.cs#L191) | 3.3 | средняя / 4 ч |
| [S036](#s036) | Расчёт суточной нормы без записи | `GET /api/calories/calculate` | [CaloriesController.Calculate](../FitGy/Controllers/NutritionController/CaloriesController.cs#L27) | 3.4 | средняя / 4 ч |
| [S037](#s037) | Чтение настроек питания | `GET /api/nutrition-settings` | [NutritionSettingsController.Get](../FitGy/Controllers/NutritionController/NutritionSettingsController.cs#L19) | 3.4 | средняя / 4 ч |
| [S038](#s038) | Проверка и сохранение настроек питания | `PUT /api/nutrition-settings` | [NutritionSettingsController.Save](../FitGy/Controllers/NutritionController/NutritionSettingsController.cs#L32) | 3.4 | средняя / 4 ч |
| [S039](#s039) | Чтение допустимых рецептов списком или по ID | `GET /api/meal-plans/recipe-candidates` / `GET /api/meal-plans/recipe-candidates/{recipeId:int}` | [MealPlanGenerationController.GetCandidates](../FitGy/Controllers/NutritionController/MealPlanGenerationController.cs#L194) | 4.1 | средняя / 4 ч |
| [S040](#s040) | Подбор многокомпонентного меню и улучшение порций | Внутренний поток | [MealPlanBuilder.cs](../FitGy/Services/NutritionService/MealPlanBuilder.cs) | 4.2 | высокая / 7 ч |
| [S041](#s041) | Снимок блюда и чтение старых данных | Внутренний поток | [MealSnapshotService.cs](../FitGy/Services/NutritionService/MealSnapshotService.cs) | 4.3 | высокая / 5 ч |
| [S042](#s042) | Генерация и сохранение плана питания | `POST /api/meal-plans/generate` | [MealPlanGenerationController.Generate](../FitGy/Controllers/NutritionController/MealPlanGenerationController.cs#L23) | 4.3 | высокая / 5 ч |
| [S043](#s043) | Чтение плана питания по дням | `GET /api/meal-plans/{id:int}/days` | [MealPlanGenerationController.GetDays](../FitGy/Controllers/NutritionController/MealPlanGenerationController.cs#L178) | 4.3 | высокая / 5 ч |
| [S044](#s044) | Чтение планов питания | `GET /api/meal-plans` | [MealPlansController.GetMealPlans](../FitGy/Controllers/NutritionController/MealPlansController.cs#L22) | 4.3 | высокая / 5 ч |
| [S045](#s045) | Чтение плана питания | `GET /api/meal-plans/{id:int}` | [MealPlansController.GetMealPlanById](../FitGy/Controllers/NutritionController/MealPlansController.cs#L35) | 4.3 | высокая / 5 ч |
| [S046](#s046) | Удаление плана питания | `DELETE /api/meal-plans/{id:int}` | [MealPlansController.DeleteMealPlan](../FitGy/Controllers/NutritionController/MealPlansController.cs#L52) | 4.3 | высокая / 5 ч |
| [S047](#s047) | Чтение позиций приёмов пищи | `GET /api/meal-items` | [MealItemsController.GetMealItems](../FitGy/Controllers/NutritionController/MealItemsController.cs#L24) | 4.4 | высокая / 5 ч |
| [S048](#s048) | Чтение позиции приёма пищи | `GET /api/meal-items/{id:int}` | [MealItemsController.GetMealItemById](../FitGy/Controllers/NutritionController/MealItemsController.cs#L37) | 4.4 | высокая / 5 ч |
| [S049](#s049) | Создание позиции приёма пищи | `POST /api/meal-items` | [MealItemsController.CreateMealItem](../FitGy/Controllers/NutritionController/MealItemsController.cs#L54) | 4.4 | высокая / 5 ч |
| [S050](#s050) | Изменение позиции приёма пищи | `PUT /api/meal-items/{id:int}` | [MealItemsController.UpdateMealItem](../FitGy/Controllers/NutritionController/MealItemsController.cs#L109) | 4.4 | высокая / 5 ч |
| [S051](#s051) | Удаление позиции приёма пищи | `DELETE /api/meal-items/{id:int}` | [MealItemsController.DeleteMealItem](../FitGy/Controllers/NutritionController/MealItemsController.cs#L185) | 4.4 | высокая / 5 ч |
| [S052](#s052) | Изменение числа порций блюда | `PUT /api/nutrition/items/{id:int}/portions` | [NutritionController.SetPortions](../FitGy/Controllers/NutritionController/NutritionController.cs#L21) | 4.4 | высокая / 5 ч |
| [S053](#s053) | Изменение граммов продукта | `PUT /api/nutrition/items/{id:int}/grams` | [NutritionController.SetWeight](../FitGy/Controllers/NutritionController/NutritionController.cs#L32) | 4.4 | высокая / 5 ч |
| [S054](#s054) | Правка ингредиентов блюда | `PUT /api/nutrition/items/{id:int}/ingredients` | [NutritionController.SetIngredients](../FitGy/Controllers/NutritionController/NutritionController.cs#L44) | 4.4 | высокая / 5 ч |
| [S055](#s055) | Явная или автоматическая замена блюда | `POST /api/nutrition/items/{id:int}/replace` | [NutritionController.Replace](../FitGy/Controllers/NutritionController/NutritionController.cs#L87) | 4.4 | высокая / 5 ч |
| [S056](#s056) | Добавление рецепта или напитка к приёму | `POST /api/nutrition/meals/{mealId:int}/items` | [NutritionController.Add](../FitGy/Controllers/NutritionController/NutritionController.cs#L138) | 4.4 | высокая / 5 ч |
| [S057](#s057) | Удаление позиции из приёма | `DELETE /api/nutrition/items/{id:int}` | [NutritionController.Delete](../FitGy/Controllers/NutritionController/NutritionController.cs#L160) | 4.4 | высокая / 5 ч |
| [S058](#s058) | Изменение отметки приёма | `PUT /api/nutrition/meals/{mealId:int}/status` | [NutritionController.SetStatus](../FitGy/Controllers/NutritionController/NutritionController.cs#L168) | 4.4 | высокая / 5 ч |
| [S059](#s059) | Список покупок JSON | `GET /api/nutrition/plans/{id:int}/shopping-list` | [NutritionController.Shopping](../FitGy/Controllers/NutritionController/NutritionController.cs#L185) | 4.5 | средняя / 3 ч |
| [S060](#s060) | Список покупок CSV | `GET /api/nutrition/plans/{id:int}/shopping-list.csv` | [NutritionController.DownloadShopping](../FitGy/Controllers/NutritionController/NutritionController.cs#L192) | 4.5 | средняя / 3 ч |
| [S061](#s061) | Статистика питания по одному плану | `GET /api/nutrition/plans/{id:int}/statistics` | [NutritionController.Statistics](../FitGy/Controllers/NutritionController/NutritionController.cs#L207) | 4.5 | средняя / 3 ч |
| [S062](#s062) | Чтение оборудования | `GET /api/equipments` | [EquipmentsController.GetEquipments](../FitGy/Controllers/WorkoutController/EquipmentsController.cs#L23) | 5.1 | базовая / 4 ч |
| [S063](#s063) | Чтение элемента оборудования | `GET /api/equipments/{id:int}` | [EquipmentsController.GetEquipmentById](../FitGy/Controllers/WorkoutController/EquipmentsController.cs#L34) | 5.1 | базовая / 4 ч |
| [S064](#s064) | Создание элемента оборудования | `POST /api/equipments` | [EquipmentsController.CreateEquipment](../FitGy/Controllers/WorkoutController/EquipmentsController.cs#L50) | 5.1 | базовая / 4 ч |
| [S065](#s065) | Изменение элемента оборудования | `PUT /api/equipments/{id:int}` | [EquipmentsController.UpdateEquipment](../FitGy/Controllers/WorkoutController/EquipmentsController.cs#L87) | 5.1 | базовая / 4 ч |
| [S066](#s066) | Удаление элемента оборудования | `DELETE /api/equipments/{id:int}` | [EquipmentsController.DeleteEquipment](../FitGy/Controllers/WorkoutController/EquipmentsController.cs#L125) | 5.1 | базовая / 4 ч |
| [S067](#s067) | Чтение упражнений | `GET /api/exercises` | [ExercisesController.GetExercises](../FitGy/Controllers/WorkoutController/ExercisesController.cs#L27) | 5.1 | базовая / 4 ч |
| [S068](#s068) | Чтение упражнения | `GET /api/exercises/{id:int}` | [ExercisesController.GetExerciseById](../FitGy/Controllers/WorkoutController/ExercisesController.cs#L61) | 5.1 | базовая / 4 ч |
| [S069](#s069) | Создание упражнения | `POST /api/exercises` | [ExercisesController.CreateExercise](../FitGy/Controllers/WorkoutController/ExercisesController.cs#L133) | 5.1 | базовая / 4 ч |
| [S070](#s070) | Изменение упражнения | `PUT /api/exercises/{id:int}` | [ExercisesController.UpdateExercise](../FitGy/Controllers/WorkoutController/ExercisesController.cs#L151) | 5.1 | базовая / 4 ч |
| [S071](#s071) | Удаление упражнения | `DELETE /api/exercises/{id:int}` | [ExercisesController.DeleteExercise](../FitGy/Controllers/WorkoutController/ExercisesController.cs#L170) | 5.1 | базовая / 4 ч |
| [S072](#s072) | Чтение мышечных групп | `GET /api/muscle-groups` | [MuscleGroupsController.GetMuscleGroups](../FitGy/Controllers/WorkoutController/MuscleGroupsController.cs#L22) | 5.1 | базовая / 4 ч |
| [S073](#s073) | Чтение мышечной группы | `GET /api/muscle-groups/{id:int}` | [MuscleGroupsController.GetMuscleGroupById](../FitGy/Controllers/WorkoutController/MuscleGroupsController.cs#L33) | 5.1 | базовая / 4 ч |
| [S074](#s074) | Создание мышечной группы | `POST /api/muscle-groups` | [MuscleGroupsController.CreateMuscleGroup](../FitGy/Controllers/WorkoutController/MuscleGroupsController.cs#L49) | 5.1 | базовая / 4 ч |
| [S075](#s075) | Изменение мышечной группы | `PUT /api/muscle-groups/{id:int}` | [MuscleGroupsController.UpdateMuscleGroup](../FitGy/Controllers/WorkoutController/MuscleGroupsController.cs#L86) | 5.1 | базовая / 4 ч |
| [S076](#s076) | Удаление мышечной группы | `DELETE /api/muscle-groups/{id:int}` | [MuscleGroupsController.DeleteMuscleGroup](../FitGy/Controllers/WorkoutController/MuscleGroupsController.cs#L124) | 5.1 | базовая / 4 ч |
| [S077](#s077) | Чтение мышц | `GET /api/muscles` | [MusclesController.GetMuscles](../FitGy/Controllers/WorkoutController/MusclesController.cs#L22) | 5.1 | базовая / 4 ч |
| [S078](#s078) | Чтение мышцы | `GET /api/muscles/{id:int}` | [MusclesController.GetMuscleById](../FitGy/Controllers/WorkoutController/MusclesController.cs#L42) | 5.1 | базовая / 4 ч |
| [S079](#s079) | Создание мышцы | `POST /api/muscles` | [MusclesController.CreateMuscle](../FitGy/Controllers/WorkoutController/MusclesController.cs#L67) | 5.1 | базовая / 4 ч |
| [S080](#s080) | Изменение мышцы | `PUT /api/muscles/{id:int}` | [MusclesController.UpdateMuscle](../FitGy/Controllers/WorkoutController/MusclesController.cs#L120) | 5.1 | базовая / 4 ч |
| [S081](#s081) | Удаление мышцы | `DELETE /api/muscles/{id:int}` | [MusclesController.DeleteMuscle](../FitGy/Controllers/WorkoutController/MusclesController.cs#L174) | 5.1 | базовая / 4 ч |
| [S082](#s082) | Поиск активных упражнений с фильтрами | `GET /api/exercise-library` | [ExerciseLibraryController.Search](../FitGy/Controllers/WorkoutController/ExerciseLibraryController.cs#L16) | 5.2 | средняя / 3 ч |
| [S083](#s083) | Подбор каталога упражнений по мышце | `GET /api/exercise-library/muscles/{muscleId:int}/exercises` | [ExerciseLibraryController.GetByMuscle](../FitGy/Controllers/WorkoutController/ExerciseLibraryController.cs#L72) | 5.2 | средняя / 3 ч |
| [S084](#s084) | Каталог имён объектов с привязками | `GET /api/muscle-model/catalog` | [MuscleModelController.GetCatalog](../FitGy/Controllers/WorkoutController/MuscleModelController.cs#L30) | 5.2 | средняя / 3 ч |
| [S085](#s085) | Описание объекта, его мышца и упражнения | `GET /api/muscle-model/objects/{objectName}` | [MuscleModelController.GetObject](../FitGy/Controllers/WorkoutController/MuscleModelController.cs#L43) | 5.2 | средняя / 3 ч |
| [S086](#s086) | Сохранение либо снятие привязки объекта | `PUT /api/muscle-model/mappings/{objectName}` | [MuscleModelController.SaveMapping](../FitGy/Controllers/WorkoutController/MuscleModelController.cs#L72) | 5.2 | средняя / 3 ч |
| [S087](#s087) | Чтение тренировочной анкеты | `GET /api/training-settings` | [TrainingSettingsController.Get](../FitGy/Controllers/WorkoutController/TrainingSettingsController.cs#L27) | 5.3 | средняя / 3 ч |
| [S088](#s088) | Проверка и сохранение тренировочной анкеты | `PUT /api/training-settings` | [TrainingSettingsController.Save](../FitGy/Controllers/WorkoutController/TrainingSettingsController.cs#L39) | 5.3 | средняя / 3 ч |
| [S089](#s089) | Календарь тренировок и отдыха по анкете | `GET /api/workout-calendar/preview` | [WorkoutCalendarController.Preview](../FitGy/Controllers/WorkoutController/WorkoutCalendarController.cs#L25) | 5.3 | средняя / 3 ч |
| [S090](#s090) | Календарь сохранённой программы и статусы | `GET /api/workout-calendar/program/{programId:int}` | [WorkoutCalendarController.Program](../FitGy/Controllers/WorkoutController/WorkoutCalendarController.cs#L51) | 5.3 | средняя / 3 ч |
| [S091](#s091) | Чтение строк тренировочного плана | `GET /api/plan-workouts` | [PlanWorkoutsController.GetPlanWorkouts](../FitGy/Controllers/WorkoutController/PlanWorkoutsController.cs#L103) | 5.4 | высокая / 5 ч |
| [S092](#s092) | Чтение строки тренировочного плана | `GET /api/plan-workouts/{id:int}` | [PlanWorkoutsController.GetPlanWorkoutById](../FitGy/Controllers/WorkoutController/PlanWorkoutsController.cs#L121) | 5.4 | высокая / 5 ч |
| [S093](#s093) | Создание строки тренировочного плана | `POST /api/plan-workouts` | [PlanWorkoutsController.CreatePlanWorkout](../FitGy/Controllers/WorkoutController/PlanWorkoutsController.cs#L139) | 5.4 | высокая / 5 ч |
| [S094](#s094) | Изменение строки тренировочного плана | `PUT /api/plan-workouts/{id:int}` | [PlanWorkoutsController.UpdatePlanWorkout](../FitGy/Controllers/WorkoutController/PlanWorkoutsController.cs#L197) | 5.4 | высокая / 5 ч |
| [S095](#s095) | Удаление строки тренировочного плана | `DELETE /api/plan-workouts/{id:int}` | [PlanWorkoutsController.DeletePlanWorkout](../FitGy/Controllers/WorkoutController/PlanWorkoutsController.cs#L299) | 5.4 | высокая / 5 ч |
| [S096](#s096) | Чтение тренировочных программ | `GET /api/workout-programs` | [WorkoutProgramsController.GetWorkoutPrograms](../FitGy/Controllers/WorkoutController/WorkoutProgramsController.cs#L85) | 5.4 | высокая / 5 ч |
| [S097](#s097) | Чтение тренировочной программы | `GET /api/workout-programs/{id:int}` | [WorkoutProgramsController.GetWorkoutProgramById](../FitGy/Controllers/WorkoutController/WorkoutProgramsController.cs#L103) | 5.4 | высокая / 5 ч |
| [S098](#s098) | Создание тренировочной программы | `POST /api/workout-programs` | [WorkoutProgramsController.CreateWorkoutProgram](../FitGy/Controllers/WorkoutController/WorkoutProgramsController.cs#L123) | 5.4 | высокая / 5 ч |
| [S099](#s099) | Изменение тренировочной программы | `PUT /api/workout-programs/{id:int}` | [WorkoutProgramsController.UpdateWorkoutProgram](../FitGy/Controllers/WorkoutController/WorkoutProgramsController.cs#L162) | 5.4 | высокая / 5 ч |
| [S100](#s100) | Удаление тренировочной программы | `DELETE /api/workout-programs/{id:int}` | [WorkoutProgramsController.DeleteWorkoutProgram](../FitGy/Controllers/WorkoutController/WorkoutProgramsController.cs#L218) | 5.4 | высокая / 5 ч |
| [S101](#s101) | Чтение тренировок | `GET /api/workouts` | [WorkoutsController.GetWorkouts](../FitGy/Controllers/WorkoutController/WorkoutsController.cs#L84) | 5.4 | высокая / 5 ч |
| [S102](#s102) | Чтение тренировки | `GET /api/workouts/{id:int}` | [WorkoutsController.GetWorkoutById](../FitGy/Controllers/WorkoutController/WorkoutsController.cs#L104) | 5.4 | высокая / 5 ч |
| [S103](#s103) | Создание тренировки | `POST /api/workouts` | [WorkoutsController.CreateWorkout](../FitGy/Controllers/WorkoutController/WorkoutsController.cs#L128) | 5.4 | высокая / 5 ч |
| [S104](#s104) | Изменение тренировки | `PUT /api/workouts/{id:int}` | [WorkoutsController.UpdateWorkout](../FitGy/Controllers/WorkoutController/WorkoutsController.cs#L176) | 5.4 | высокая / 5 ч |
| [S105](#s105) | Удаление тренировки | `DELETE /api/workouts/{id:int}` | [WorkoutsController.DeleteWorkout](../FitGy/Controllers/WorkoutController/WorkoutsController.cs#L235) | 5.4 | высокая / 5 ч |
| [S106](#s106) | Подготовка допустимых упражнений для генератора | Внутренний поток | [ExerciseSelectionService.cs](../FitGy/Services/WorkoutService/ExerciseSelectionService.cs) | 6.1 | средняя / 4 ч |
| [S107](#s107) | Схема тренировок, дозировка и недельный объём | Внутренний поток | [WorkoutPlanBuilder.cs](../FitGy/Services/WorkoutService/WorkoutPlanBuilder.cs) | 6.2 | высокая / 6 ч |
| [S108](#s108) | Предпросмотр сгенерированной программы | `GET /api/workout-generation/preview` | [WorkoutGenerationController.Preview](../FitGy/Controllers/WorkoutController/WorkoutGenerationController.cs#L15) | 6.3 | высокая / 3 ч |
| [S109](#s109) | Формирование и сохранение тренировочной программы | `POST /api/workout-generation` | [WorkoutGenerationController.Generate](../FitGy/Controllers/WorkoutController/WorkoutGenerationController.cs#L30) | 6.3 | высокая / 3 ч |
| [S110](#s110) | Карточка тренировки с планом и статусом редактирования | `GET /api/workout-editing/workouts/{workoutId:int}` | [WorkoutEditingController.Card](../FitGy/Controllers/WorkoutController/WorkoutEditingController.cs#L26) | 6.4 | высокая / 5 ч |
| [S111](#s111) | Ранжированные альтернативы упражнения | `GET /api/workout-editing/workouts/{workoutId:int}/exercises/{planId:int}/alternatives` | [WorkoutEditingController.Alternatives](../FitGy/Controllers/WorkoutController/WorkoutEditingController.cs#L30) | 6.4 | высокая / 5 ч |
| [S112](#s112) | Замена упражнения до старта | `PUT /api/workout-editing/workouts/{workoutId:int}/exercises/{planId:int}/replace` | [WorkoutEditingController.Replace](../FitGy/Controllers/WorkoutController/WorkoutEditingController.cs#L35) | 6.4 | высокая / 5 ч |
| [S113](#s113) | Добавление упражнения в тренировку | `POST /api/workout-editing/workouts/{workoutId:int}/exercises` | [WorkoutEditingController.Add](../FitGy/Controllers/WorkoutController/WorkoutEditingController.cs#L40) | 6.4 | высокая / 5 ч |
| [S114](#s114) | Удаление упражнения с сохранением непустого плана | `DELETE /api/workout-editing/workouts/{workoutId:int}/exercises/{planId:int}` | [WorkoutEditingController.Remove](../FitGy/Controllers/WorkoutController/WorkoutEditingController.cs#L44) | 6.4 | высокая / 5 ч |
| [S115](#s115) | Переупорядочивание упражнений | `PUT /api/workout-editing/workouts/{workoutId:int}/exercises/order` | [WorkoutEditingController.Reorder](../FitGy/Controllers/WorkoutController/WorkoutEditingController.cs#L48) | 6.4 | высокая / 5 ч |
| [S116](#s116) | Правка предписанной нагрузки | `PUT /api/workout-editing/workouts/{workoutId:int}/exercises/{planId:int}/load` | [WorkoutEditingController.Load](../FitGy/Controllers/WorkoutController/WorkoutEditingController.cs#L52) | 6.4 | высокая / 5 ч |
| [S117](#s117) | Перенос на дату внутри программы | `PUT /api/workout-editing/workouts/{workoutId:int}/reschedule` | [WorkoutEditingController.Reschedule](../FitGy/Controllers/WorkoutController/WorkoutEditingController.cs#L57) | 6.4 | высокая / 5 ч |
| [S118](#s118) | Ручная отметка пропуска | `PUT /api/workout-editing/workouts/{workoutId:int}/skipped` | [WorkoutEditingController.SetSkipped](../FitGy/Controllers/WorkoutController/WorkoutEditingController.cs#L62) | 6.4 | высокая / 5 ч |
| [S119](#s119) | Пропущенные тренировки и возможные даты | `GET /api/workout-guidance/missed` | [WorkoutGuidanceController.Missed](../FitGy/Controllers/WorkoutController/WorkoutGuidanceController.cs#L35) | 6.4 | высокая / 5 ч |
| [S120](#s120) | Перенос пропущенной тренировки | `POST /api/workout-guidance/workouts/{workoutId:int}/recover` | [WorkoutGuidanceController.Recover](../FitGy/Controllers/WorkoutController/WorkoutGuidanceController.cs#L44) | 6.4 | высокая / 5 ч |
| [S121](#s121) | Список собственных шаблонов | `GET /api/workout-templates` | [WorkoutTemplatesController.List](../FitGy/Controllers/WorkoutController/WorkoutTemplatesController.cs#L16) | 6.5 | средняя / 4 ч |
| [S122](#s122) | Чтение состава шаблона | `GET /api/workout-templates/{id:int}` | [WorkoutTemplatesController.Get](../FitGy/Controllers/WorkoutController/WorkoutTemplatesController.cs#L20) | 6.5 | средняя / 4 ч |
| [S123](#s123) | Шаблон из сохранённой тренировки | `POST /api/workout-templates/from-workout` | [WorkoutTemplatesController.Create](../FitGy/Controllers/WorkoutController/WorkoutTemplatesController.cs#L28) | 6.5 | средняя / 4 ч |
| [S124](#s124) | Замена состава тренировки по шаблону | `POST /api/workout-templates/{id:int}/apply/{workoutId:int}` | [WorkoutTemplatesController.Apply](../FitGy/Controllers/WorkoutController/WorkoutTemplatesController.cs#L41) | 6.5 | средняя / 4 ч |
| [S125](#s125) | Шаблон с заданными упражнениями | `POST /api/workout-templates` | [WorkoutTemplatesController.CreateCustom](../FitGy/Controllers/WorkoutController/WorkoutTemplatesController.cs#L50) | 6.5 | средняя / 4 ч |
| [S126](#s126) | Удаление шаблона | `DELETE /api/workout-templates/{id:int}` | [WorkoutTemplatesController.Delete](../FitGy/Controllers/WorkoutController/WorkoutTemplatesController.cs#L63) | 6.5 | средняя / 4 ч |
| [S127](#s127) | Назначение новой тренировки по шаблону | `POST /api/workout-templates/{id:int}/schedule` | [WorkoutTemplatesController.Schedule](../FitGy/Controllers/WorkoutController/WorkoutTemplatesController.cs#L72) | 6.5 | средняя / 4 ч |
| [S128](#s128) | Агрегирование завершённых подходов в результат | Внутренний поток | [WorkoutResult.cs](../FitGy/Models/Workout/WorkoutResult.cs) | 7.1 | высокая / 4 ч |
| [S129](#s129) | Чтение результатов тренировок | `GET /api/workout-results` | [WorkoutResultsController.GetWorkoutResults](../FitGy/Controllers/WorkoutController/WorkoutResultsController.cs#L54) | 7.1 | высокая / 4 ч |
| [S130](#s130) | Чтение результата тренировки | `GET /api/workout-results/{id:int}` | [WorkoutResultsController.GetWorkoutResultById](../FitGy/Controllers/WorkoutController/WorkoutResultsController.cs#L72) | 7.1 | высокая / 4 ч |
| [S131](#s131) | Запуск обычной тренировочной сессии | `POST /api/workout-sessions/start` | [WorkoutSessionsController.StartWorkout](../FitGy/Controllers/WorkoutController/WorkoutSessionsController.cs#L100) | 7.1 | высокая / 4 ч |
| [S132](#s132) | Чтение сессии с результатами и подходами | `GET /api/workout-sessions/{id:int}` | [WorkoutSessionsController.GetSession](../FitGy/Controllers/WorkoutController/WorkoutSessionsController.cs#L159) | 7.1 | высокая / 4 ч |
| [S133](#s133) | Чтение статуса сессии по тренировке | `GET /api/workout-sessions/workout/{workoutId:int}` | [WorkoutSessionsController.GetSessionByWorkout](../FitGy/Controllers/WorkoutController/WorkoutSessionsController.cs#L239) | 7.1 | высокая / 4 ч |
| [S134](#s134) | Пакетное создание результата и подходов | `POST /api/workout-sessions/{id:int}/results` | [WorkoutSessionsController.CreateExerciseResult](../FitGy/Controllers/WorkoutController/WorkoutSessionsController.cs#L274) | 7.1 | высокая / 4 ч |
| [S135](#s135) | Пакетное обновление результата и замена подходов | `PUT /api/workout-sessions/{id:int}/results/{exerciseId:int}` | [WorkoutSessionsController.UpdateExerciseResult](../FitGy/Controllers/WorkoutController/WorkoutSessionsController.cs#L278) | 7.1 | высокая / 4 ч |
| [S136](#s136) | Базовое детальное завершение тренировки | `POST /api/workout-sessions/{id:int}/complete` | [WorkoutSessionsController.CompleteWorkout](../FitGy/Controllers/WorkoutController/WorkoutSessionsController.cs#L361) | 7.1 | высокая / 4 ч |
| [S137](#s137) | Восстановление текущего состояния и результатов | `GET /api/workout-live/workout/{workoutId:int}` | [WorkoutLiveController.State](../FitGy/Controllers/WorkoutController/WorkoutLiveController.cs#L24) | 7.2 | высокая / 5 ч |
| [S138](#s138) | Старт или возврат существующей сессии | `POST /api/workout-live/workout/{workoutId:int}/start-or-restore` | [WorkoutLiveController.StartOrRestore](../FitGy/Controllers/WorkoutController/WorkoutLiveController.cs#L28) | 7.2 | высокая / 5 ч |
| [S139](#s139) | Пауза интерактивной сессии | `POST /api/workout-live/{sessionId:int}/pause` | [WorkoutLiveController.Pause](../FitGy/Controllers/WorkoutController/WorkoutLiveController.cs#L32) | 7.2 | высокая / 5 ч |
| [S140](#s140) | Возобновление после паузы | `POST /api/workout-live/{sessionId:int}/resume` | [WorkoutLiveController.Resume](../FitGy/Controllers/WorkoutController/WorkoutLiveController.cs#L36) | 7.2 | высокая / 5 ч |
| [S141](#s141) | Запуск таймера отдыха | `POST /api/workout-live/{sessionId:int}/rest/start` | [WorkoutLiveController.StartRest](../FitGy/Controllers/WorkoutController/WorkoutLiveController.cs#L40) | 7.2 | высокая / 5 ч |
| [S142](#s142) | Остановка таймера отдыха | `POST /api/workout-live/{sessionId:int}/rest/stop` | [WorkoutLiveController.StopRest](../FitGy/Controllers/WorkoutController/WorkoutLiveController.cs#L44) | 7.2 | высокая / 5 ч |
| [S143](#s143) | Быстрая отметка выполнения тренировки | `POST /api/workout-sessions/workout/{workoutId:int}/quick-complete` | [WorkoutCompletionController.QuickComplete](../FitGy/Controllers/WorkoutController/WorkoutCompletionController.cs#L16) | 7.3 | высокая / 5 ч |
| [S144](#s144) | Отмена быстрой отметки | `POST /api/workout-sessions/workout/{workoutId:int}/undo-quick-complete` | [WorkoutCompletionController.UndoQuickComplete](../FitGy/Controllers/WorkoutController/WorkoutCompletionController.cs#L25) | 7.3 | высокая / 5 ч |
| [S145](#s145) | Сохранение одного подхода | `PUT /api/workout-live/{sessionId:int}/exercises/{exerciseId:int}/sets/{setNumber:int}` | [WorkoutLiveController.SaveSet](../FitGy/Controllers/WorkoutController/WorkoutLiveController.cs#L48) | 7.3 | высокая / 5 ч |
| [S146](#s146) | Замена упражнения во время сессии | `POST /api/workout-live/{sessionId:int}/replace-exercise` | [WorkoutLiveController.Replace](../FitGy/Controllers/WorkoutController/WorkoutLiveController.cs#L53) | 7.3 | высокая / 5 ч |
| [S147](#s147) | Детальное завершение с отзывом | `POST /api/workout-live/{sessionId:int}/finish` | [WorkoutLiveController.Finish](../FitGy/Controllers/WorkoutController/WorkoutLiveController.cs#L58) | 7.3 | высокая / 5 ч |
| [S148](#s148) | Рекомендации по прогрессии нагрузки | `GET /api/workout-guidance/workouts/{workoutId:int}/progression` | [WorkoutGuidanceController.Progression](../FitGy/Controllers/WorkoutController/WorkoutGuidanceController.cs#L19) | 7.4 | высокая / 4 ч |
| [S149](#s149) | Рекомендации по подготовке и заминке | `GET /api/workout-guidance/workouts/{workoutId:int}/preparation` | [WorkoutGuidanceController.Preparation](../FitGy/Controllers/WorkoutController/WorkoutGuidanceController.cs#L27) | 7.4 | высокая / 4 ч |
| [S150](#s150) | Список замеров с фильтром и пагинацией | `GET /api/progress/measurements` | [ProgressController.Measurements](../FitGy/Controllers/ProgressController.cs#L66) | 8.1 | базовая / 3 ч |
| [S151](#s151) | Чтение одного замера | `GET /api/progress/measurements/{id:int}` | [ProgressController.Measurement](../FitGy/Controllers/ProgressController.cs#L83) | 8.1 | базовая / 3 ч |
| [S152](#s152) | Запись замера тела | `POST /api/progress/measurements` | [ProgressController.Create](../FitGy/Controllers/ProgressController.cs#L92) | 8.1 | базовая / 3 ч |
| [S153](#s153) | Редактирование замера тела | `PUT /api/progress/measurements/{id:int}` | [ProgressController.Update](../FitGy/Controllers/ProgressController.cs#L107) | 8.1 | базовая / 3 ч |
| [S154](#s154) | Удаление замера тела | `DELETE /api/progress/measurements/{id:int}` | [ProgressController.Delete](../FitGy/Controllers/ProgressController.cs#L122) | 8.1 | базовая / 3 ч |
| [S155](#s155) | Динамика веса | `GET /api/progress/weight-trend` | [ProgressController.WeightTrend](../FitGy/Controllers/ProgressController.cs#L133) | 8.1 | базовая / 3 ч |
| [S156](#s156) | Статистика тренировок за период | `GET /api/progress/workouts` | [ProgressController.WorkoutStats](../FitGy/Controllers/ProgressController.cs#L148) | 8.2 | средняя / 4 ч |
| [S157](#s157) | Личные рекорды по упражнениям | `GET /api/progress/records` | [ProgressController.PersonalRecords](../FitGy/Controllers/ProgressController.cs#L159) | 8.2 | средняя / 4 ч |
| [S158](#s158) | Динамика отдельного упражнения | `GET /api/progress/exercises/{exerciseId:int}/trend` | [ProgressController.ExerciseTrend](../FitGy/Controllers/ProgressController.cs#L168) | 8.2 | средняя / 4 ч |
| [S159](#s159) | История и прогресс питания за период | `GET /api/progress/nutrition` | [ProgressController.Nutrition](../FitGy/Controllers/ProgressController.cs#L178) | 8.2 | средняя / 4 ч |
| [S160](#s160) | Сводка для выбранной даты | `GET /api/dashboard` | [DashboardController.Today](../FitGy/Controllers/DashboardController.cs#L14) | 8.3 | средняя / 3 ч |
| [S161](#s161) | Выполнение и чтение серверных тестов | Внутренний поток | [FitGy.Tests](../FitGy.Tests) | 8.4 | высокая / 6 ч |

### 3.1. Подробные карточки сценариев

Карточку читать вместе с указанным уроком. Карточка фиксирует вход, основную ветку, вызовы, данные и результат. Урок добавляет общий алгоритм, последовательность проверки, практику и вопросы. В списках модельных полей приведены ключи и поля, задействованные в соответствующей цепочке. Для сервисных обёрток внутренняя ветка ошибок возвращается через обработчик контроллера.

<a id="s001"></a>

#### S001 — Запуск и конвейер запроса

**Урок 1.1** · базовая · 3 ч на весь урок. **Входные знания.** Фундамент C#, HTTP, JSON.

- **Точка входа.** [FitGy/Program.cs](../FitGy/Program.cs) · `CreateBuilder, AddDbContext, AddIdentity, AddControllersWithViews, UseRouting, UseAuthentication, UseAuthorization, MapControllers` · внутренний запуск.
- **Разбор.** Алгоритм, данные, проверки, практический пример и вопросы приведены в уроке 1.1.

<a id="s002"></a>

#### S002 — Серверная обработка перехода по почтовой ссылке

**Урок 1.1** · базовая · 3 ч на весь урок. **Входные знания.** Фундамент C#, HTTP, JSON.

- **Точка входа.** [FitGy/Program.cs](../FitGy/Program.cs) · `MapGet` · `GET /account/{action}`.
- **Разбор.** Алгоритм, данные, проверки, практический пример и вопросы приведены в уроке 1.1.

<a id="s003"></a>

#### S003 — Защищённая выдача страницы администратора

**Урок 1.1** · базовая · 3 ч на весь урок. **Входные знания.** Фундамент C#, HTTP, JSON.

- **Вызов.** `GET /html/admin.html` · `AdminController.Page` · [исходник](../FitGy/Controllers/AdminController.cs#L18) · доступ: Admin.
- **Вход.** параметров предметной области нет.
- **Последовательность.** Выдаёт защищённый файл с заголовком Cache-Control no-store.
- **Хранение.** Запрос к PostgreSQL напрямую в извлечённой цепочке отсутствует. 
- **Результат.** файл Pages/admin.html с Cache-Control: no-store. В коде видны статусы 200.

<a id="s004"></a>

#### S004 — Построение EF-модели и жизненный цикл миграций

**Урок 1.2** · высокая · 5 ч на весь урок. **Входные знания.** Урок 1.1, SQL SELECT, PK/FK.

- **Точка входа.** [FitGy/Data/FitGyDbContext.cs](../FitGy/Data/FitGyDbContext.cs) · `OnModelCreating, модель Identity, snapshot, Up/Down` · внутренний запуск.
- **Разбор.** Алгоритм, данные, проверки, практический пример и вопросы приведены в уроке 1.2.

<a id="s005"></a>

#### S005 — Сквозные проверки владельца и блокировки

**Урок 1.3** · средняя · 3 ч на весь урок. **Входные знания.** Уроки 1.1–1.2, claims и async.

- **Точка входа.** [FitGy/Data/MealAccess.cs](../FitGy/Data/MealAccess.cs) · `Scope, VisibleTo, LockMealAsync; WorkoutLocks.LockWorkoutAsync/LockSessionAsync; FitGyDbContext.WorkoutsForUser` · внутренний запуск.
- **Разбор.** Алгоритм, данные, проверки, практический пример и вопросы приведены в уроке 1.3.

<a id="s006"></a>

#### S006 — Выдача токена CSRF

**Урок 1.3** · средняя · 3 ч на весь урок. **Входные знания.** Уроки 1.1–1.2, claims и async.

- **Вызов.** `GET /api/auth/csrf-token` · `AuthController.GetCsrfToken` · [исходник](../FitGy/Controllers/AuthController.cs#L137) · доступ: открытый.
- **Вход.** параметров предметной области нет.
- **Последовательность.** IAntiforgery.GetAndStoreTokens создаёт пару значений, токен запроса возвращается в JSON.
- **Связанные вызовы.** `IAntiforgery.GetAndStoreTokens`.
- **Хранение.** Запрос к PostgreSQL напрямую в извлечённой цепочке отсутствует. 
- **Результат.** `csrfToken` в теле и antiforgery cookie при необходимости. В коде видны статусы 200.

<a id="s007"></a>

#### S007 — Регистрация пользователя

**Урок 2.1** · базовая · 3 ч на весь урок. **Входные знания.** Урок 1.3, Identity и cookies.

- **Вызов.** `POST /api/auth/register` · `AuthController.Register` · [исходник](../FitGy/Controllers/AuthController.cs#L32) · доступ: открытый.
- **Вход.** `RegisterRequest request`.
- **Именованные контракты.** [RegisterRequest](../FitGy/DTOs/Account/AuthDtos.cs#L3).
- **Последовательность.** Валидация строк → создание User через Identity → назначение Client → при отказе назначения компенсирующее удаление.
- **Связанные вызовы.** `UserManager<User>.CreateAsync`, `UserManager<User>.AddToRoleAsync`, `UserManager<User>.DeleteAsync`.
- **Таблицы и поля.** `AspNetUsers` (`User` · `Id`, `UserName`, `Email`, `FullName`, `BirthDate`, `Gender`), `AspNetRoles` (`IdentityRole` · `Id`), `AspNetUserRoles` (`IdentityUserRole<string>` · `UserId`, `RoleId`).
- **Операции LINQ, EF и сохранения.** `Select`.
- **Явные ветки проверки.** `BadRequest("Заполните обязательные поля.")`, `Conflict("Логин или адрес электронной почты уже используется.")`, `BadRequest( result.Errors.Select(e => e.Description))`, `StatusCode( 500, "Не удалось назначить роль пользователя.")`.
- **Результат.** message и userId, данные аккаунта сохранены. В коде видны статусы 200, 400, 409, 500.

<a id="s008"></a>

#### S008 — Вход по логину и паролю

**Урок 2.1** · базовая · 3 ч на весь урок. **Входные знания.** Урок 1.3, Identity и cookies.

- **Вызов.** `POST /api/auth/login` · `AuthController.Login` · [исходник](../FitGy/Controllers/AuthController.cs#L85) · доступ: открытый.
- **Вход.** `LoginRequest request`.
- **Именованные контракты.** [LoginRequest](../FitGy/DTOs/Account/AuthDtos.cs#L12).
- **Последовательность.** Проверяет логин и пароль через SignInManager, включает учёт отказов и при успехе выдаёт обычную cookie сессии.
- **Связанные вызовы.** `SignInManager<User>.PasswordSignInAsync`.
- **Таблицы и поля.** `AspNetUsers` (`User` · `Id`), `AspNetRoles` (`IdentityRole` · `Id`), `AspNetUserRoles` (`IdentityUserRole<string>` · `UserId`, `RoleId`).
- **Явные ветки проверки.** `BadRequest("Введите логин и пароль.")`, `Unauthorized("Неверный логин или пароль.")`.
- **Результат.** message и сессионная cookie Identity при успехе. В коде видны статусы 200, 400, 401.

<a id="s009"></a>

#### S009 — Выход из учётной записи

**Урок 2.1** · базовая · 3 ч на весь урок. **Входные знания.** Урок 1.3, Identity и cookies.

- **Вызов.** `POST /api/auth/logout` · `AuthController.Logout` · [исходник](../FitGy/Controllers/AuthController.cs#L114) · доступ: вход.
- **Вход.** параметров предметной области нет.
- **Последовательность.** SignOutAsync удаляет cookie входа.
- **Связанные вызовы.** `SignInManager<User>.SignOutAsync`.
- **Таблицы и поля.** `AspNetUsers` (`User` · `Id`).
- **Результат.** message и завершённая сессия входа. В коде видны статусы 200.

<a id="s010"></a>

#### S010 — Сведения об авторизованном пользователе

**Урок 2.1** · базовая · 3 ч на весь урок. **Входные знания.** Урок 1.3, Identity и cookies.

- **Вызов.** `GET /api/auth/me` · `AuthController.Me` · [исходник](../FitGy/Controllers/AuthController.cs#L126) · доступ: вход.
- **Вход.** параметров предметной области нет.
- **Последовательность.** Читает имя и роли из текущего principal.
- **Хранение.** Запрос к PostgreSQL напрямую в извлечённой цепочке отсутствует. 
- **Результат.** `login`, `isAuthenticated`, `isAdmin`. В коде видны статусы 200.

<a id="s011"></a>

#### S011 — Запрос ссылки подтверждения почты

**Урок 2.2** · средняя · 4 ч на весь урок. **Входные знания.** Урок 2.1, токены, SMTP.

- **Вызов.** `POST /api/auth/request-email-confirmation` · `AccountRecoveryController.RequestEmailConfirmation` · [исходник](../FitGy/Controllers/AccountRecoveryController.cs#L22) · доступ: открытый.
- **Вход.** `EmailRequest request`.
- **Именованные контракты.** [EmailRequest](../FitGy/DTOs/Account/AccountRecoveryDtos.cs#L5).
- **Последовательность.** Проверяет конфигурацию и ищет неподтверждённый аккаунт. Генерирует токен подтверждения и отправляет ссылку; 202 одинаков для подходящего и неизвестного адреса.
- **Связанные вызовы.** `UserManager<User>.FindByEmailAsync`, `UserManager<User>.IsEmailConfirmedAsync`, `UserManager<User>.GenerateEmailConfirmationTokenAsync`, `UserManager<User>.GeneratePasswordResetTokenAsync`, [AccountEmail.SendAsync](../FitGy/Services/AccountEmail.cs#L30), [AccountEmail.CreateLink](../FitGy/Services/AccountEmail.cs#L42).
- **Методы контроллера.** `SendIfEligibleAsync`.
- **Таблицы и поля.** `AspNetUsers` (`User` · `Id`, `Email`).
- **Явные ветки проверки.** `StatusCode(StatusCodes.Status503ServiceUnavailable, "Сервис писем недоступен.")`.
- **Результат.** HTTP 202 с результатом из действия контроллера. В коде видны статусы 202, 503.

<a id="s012"></a>

#### S012 — Запрос ссылки восстановления пароля

**Урок 2.2** · средняя · 4 ч на весь урок. **Входные знания.** Урок 2.1, токены, SMTP.

- **Вызов.** `POST /api/auth/forgot-password` · `AccountRecoveryController.ForgotPassword` · [исходник](../FitGy/Controllers/AccountRecoveryController.cs#L26) · доступ: открытый.
- **Вход.** `EmailRequest request`.
- **Именованные контракты.** [EmailRequest](../FitGy/DTOs/Account/AccountRecoveryDtos.cs#L5).
- **Последовательность.** Ищет подтверждённый адрес и выдаёт отдельный токен восстановления. 202 одинаков для неизвестного и подходящего адреса, при отсутствии SMTP-конфигурации 503.
- **Связанные вызовы.** `UserManager<User>.FindByEmailAsync`, `UserManager<User>.IsEmailConfirmedAsync`, `UserManager<User>.GenerateEmailConfirmationTokenAsync`, `UserManager<User>.GeneratePasswordResetTokenAsync`, [AccountEmail.SendAsync](../FitGy/Services/AccountEmail.cs#L30), [AccountEmail.CreateLink](../FitGy/Services/AccountEmail.cs#L42).
- **Методы контроллера.** `SendIfEligibleAsync`.
- **Таблицы и поля.** `AspNetUsers` (`User` · `Id`, `Email`).
- **Явные ветки проверки.** `StatusCode(StatusCodes.Status503ServiceUnavailable, "Сервис писем недоступен.")`.
- **Результат.** HTTP 202 с результатом из действия контроллера. В коде видны статусы 202, 503.

<a id="s013"></a>

#### S013 — Подтверждение почты токеном

**Урок 2.2** · средняя · 4 ч на весь урок. **Входные знания.** Урок 2.1, токены, SMTP.

- **Вызов.** `POST /api/auth/confirm-email` · `AccountRecoveryController.ConfirmEmail` · [исходник](../FitGy/Controllers/AccountRecoveryController.cs#L30) · доступ: открытый.
- **Вход.** `VerifyEmailRequest request`.
- **Именованные контракты.** [VerifyEmailRequest](../FitGy/DTOs/Account/AccountRecoveryDtos.cs#L7).
- **Последовательность.** Identity загружает аккаунт по адресу и проверяет токен подтверждения. При ошибке 400, при успехе 204.
- **Связанные вызовы.** `UserManager<User>.FindByEmailAsync`, `UserManager<User>.ConfirmEmailAsync`.
- **Таблицы и поля.** `AspNetUsers` (`User` · `Id`, `Email`).
- **Явные ветки проверки.** `BadRequest("Ссылка недействительна или её срок истёк.")`.
- **Результат.** `NoContent()`. В коде видны статусы 204, 400.

<a id="s014"></a>

#### S014 — Восстановление пароля токеном

**Урок 2.2** · средняя · 4 ч на весь урок. **Входные знания.** Урок 2.1, токены, SMTP.

- **Вызов.** `POST /api/auth/reset-password` · `AccountRecoveryController.ResetPassword` · [исходник](../FitGy/Controllers/AccountRecoveryController.cs#L40) · доступ: открытый.
- **Вход.** `ResetPasswordRequest request`.
- **Именованные контракты.** [ResetPasswordRequest](../FitGy/DTOs/Account/AccountRecoveryDtos.cs#L11).
- **Последовательность.** Поиск подтверждённой почты → проверка токена и правил нового пароля → сброс неудачных входов и временной блокировки. Ручная блокировка защищена.
- **Связанные вызовы.** `UserManager<User>.FindByEmailAsync`, `UserManager<User>.IsEmailConfirmedAsync`, `UserManager<User>.ResetPasswordAsync`, `UserManager<User>.ResetAccessFailedCountAsync`, `UserManager<User>.GetLockoutEnabledAsync`, `UserManager<User>.GetLockoutEndDateAsync`, `UserManager<User>.SetLockoutEndDateAsync`.
- **Таблицы и поля.** `AspNetUsers` (`User` · `Id`, `Email`).
- **Операции LINQ, EF и сохранения.** `Any`, `Select`.
- **Явные ветки проверки.** `BadRequest("Ссылка недействительна или её срок истёк.")`, `BadRequest(result.Errors.Select(error => error.Description))`.
- **Результат.** `NoContent()`. В коде видны статусы 204, 400.

<a id="s015"></a>

#### S015 — Запрос ссылки для нового адреса

**Урок 2.2** · средняя · 4 ч на весь урок. **Входные знания.** Урок 2.1, токены, SMTP.

- **Вызов.** `POST /api/auth/request-email-change` · `AccountRecoveryController.RequestEmailChange` · [исходник](../FitGy/Controllers/AccountRecoveryController.cs#L65) · доступ: вход.
- **Вход.** `EmailRequest request`.
- **Именованные контракты.** [EmailRequest](../FitGy/DTOs/Account/AccountRecoveryDtos.cs#L5).
- **Последовательность.** Берёт аккаунт из principal, проверяет доступность нового адреса и формирует связанный с ним токен.
- **Связанные вызовы.** `UserManager<User>.GetUserAsync`, `UserManager<User>.FindByEmailAsync`, `UserManager<User>.GenerateChangeEmailTokenAsync`, [AccountEmail.SendAsync](../FitGy/Services/AccountEmail.cs#L30), [AccountEmail.CreateLink](../FitGy/Services/AccountEmail.cs#L42).
- **Таблицы и поля.** `AspNetUsers` (`User` · `Id`, `Email`).
- **Явные ветки проверки.** `StatusCode(StatusCodes.Status503ServiceUnavailable, "Сервис писем недоступен.")`, `Unauthorized()`.
- **Результат.** `Accepted(new { message = "Если для адреса доступна операция, мы отправим письмо." })`. В коде видны статусы 202, 401, 503.

<a id="s016"></a>

#### S016 — Подтверждение нового адреса

**Урок 2.2** · средняя · 4 ч на весь урок. **Входные знания.** Урок 2.1, токены, SMTP.

- **Вызов.** `POST /api/auth/change-email` · `AccountRecoveryController.ChangeEmail` · [исходник](../FitGy/Controllers/AccountRecoveryController.cs#L94) · доступ: вход.
- **Вход.** `VerifyEmailRequest request`.
- **Именованные контракты.** [VerifyEmailRequest](../FitGy/DTOs/Account/AccountRecoveryDtos.cs#L7).
- **Последовательность.** Проверяет токен и уникальность адреса, затем обновляет cookie через Identity.
- **Связанные вызовы.** `UserManager<User>.GetUserAsync`, `UserManager<User>.ChangeEmailAsync`, `SignInManager<User>.RefreshSignInAsync`.
- **Таблицы и поля.** `AspNetUsers` (`User` · `Id`, `Email`), `AspNetRoles` (`IdentityRole` · `Id`), `AspNetUserRoles` (`IdentityUserRole<string>` · `UserId`, `RoleId`).
- **Явные ветки проверки.** `Unauthorized()`, `Conflict("Адрес электронной почты уже занят.")`, `BadRequest("Ссылка недействительна, её срок истёк или адрес занят.")`.
- **Результат.** `NoContent()`. В коде видны статусы 204, 400, 401, 409.

<a id="s017"></a>

#### S017 — Объединённое чтение профиля и аккаунта

**Урок 2.3** · базовая · 3 ч на весь урок. **Входные знания.** Уроки 2.1–2.2, связи один-к-одному.

- **Вызов.** `GET /api/profile/me` · `ProfileController.GetMyProfile` · [исходник](../FitGy/Controllers/ProfileController.cs#L29) · доступ: вход.
- **Вход.** параметров предметной области нет.
- **Последовательность.** Применяет входные фильтры и правила видимости, затем материализует ответ. Точный состав проекции и сортировки разобран в указанном уроке.
- **Связанные вызовы.** `UserManager<User>.GetUserAsync`, [CalorieCalculationService.AgeOn](../FitGy/Services/NutritionService/CalorieCalculationService.cs#L8).
- **Таблицы и поля.** `ProfileUsers` (`ProfileUser` · `Id`, `Height`, `Weight`, `FitnessLevel`, `TrainingGoal`, `TrainingFrequency`, `AvailableEquipment`, `UserId`), `NutritionSettings` (`NutritionSettings` · `UserId`, `Goal`, `ActivityLevel`, `PreferredProductIds`, `ExcludedProductIds`, `DailyCalories`, `Proteins`, `Fats`, `Carbohydrates`, `CalculatedTime`), `AspNetUsers` (`User` · `Id`, `UserName`, `Email`, `EmailConfirmed`, `FullName`, `BirthDate`, `Gender`).
- **Операции LINQ, EF и сохранения.** `SingleOrDefaultAsync`, `AsNoTracking`, `Select`, `Where`.
- **Явные ветки проверки.** `Unauthorized()`.
- **Результат.** аккаунт, опциональный профиль и сохранённые сведения о питании. В коде видны статусы 200, 401.

<a id="s018"></a>

#### S018 — Первичное заполнение профиля

**Урок 2.3** · базовая · 3 ч на весь урок. **Входные знания.** Уроки 2.1–2.2, связи один-к-одному.

- **Вызов.** `POST /api/profile` · `ProfileController.CreateProfile` · [исходник](../FitGy/Controllers/ProfileController.cs#L78) · доступ: вход.
- **Вход.** `CreateProfileRequest request`.
- **Именованные контракты.** [CreateProfileRequest](../FitGy/DTOs/Account/ProfileDtos.cs#L5).
- **Последовательность.** Проверяет входные данные и ссылки, создаёт запись с прикладными ограничениями и сохраняет её в EF Core.
- **Методы контроллера.** `IsTrainingGoalValid`.
- **Таблицы и поля.** `ProfileUsers` (`ProfileUser` · `Id`, `Height`, `Weight`, `FitnessLevel`, `TrainingGoal`, `TrainingFrequency`, `AvailableEquipment`, `UserId`).
- **Операции LINQ, EF и сохранения.** `AnyAsync`, `Add`, `SaveChangesAsync`.
- **Явные ветки проверки.** `Unauthorized()`, `BadRequest("Некорректные параметры профиля.")`, `Conflict("Профиль пользователя уже существует.")`.
- **Результат.** HTTP 201 с результатом из действия контроллера. В коде видны статусы 201, 400, 401, 409.

<a id="s019"></a>

#### S019 — Редактирование физических и тренировочных параметров профиля

**Урок 2.3** · базовая · 3 ч на весь урок. **Входные знания.** Уроки 2.1–2.2, связи один-к-одному.

- **Вызов.** `PUT /api/profile` · `ProfileController.UpdateProfile` · [исходник](../FitGy/Controllers/ProfileController.cs#L126) · доступ: вход.
- **Вход.** `UpdateProfileRequest request`.
- **Именованные контракты.** [UpdateProfileRequest](../FitGy/DTOs/Account/ProfileDtos.cs#L14).
- **Последовательность.** Загружает целевую запись, проверяет вход и связанные данные, применяет изменения и сохраняет.
- **Методы контроллера.** `IsTrainingGoalValid`.
- **Таблицы и поля.** `ProfileUsers` (`ProfileUser` · `Id`, `Height`, `Weight`, `FitnessLevel`, `TrainingGoal`, `TrainingFrequency`, `AvailableEquipment`, `UserId`).
- **Операции LINQ, EF и сохранения.** `FirstOrDefaultAsync`, `SaveChangesAsync`.
- **Явные ветки проверки.** `Unauthorized()`, `BadRequest("Некорректные параметры профиля.")`, `NotFound("Профиль пользователя не найден.")`.
- **Результат.** HTTP 200 с результатом из действия контроллера. В коде видны статусы 200, 400, 401, 404.

<a id="s020"></a>

#### S020 — Редактирование персональных данных аккаунта

**Урок 2.3** · базовая · 3 ч на весь урок. **Входные знания.** Уроки 2.1–2.2, связи один-к-одному.

- **Вызов.** `PUT /api/profile/personal` · `ProfileController.UpdatePersonalDetails` · [исходник](../FitGy/Controllers/ProfileController.cs#L169) · доступ: вход.
- **Вход.** `PersonalDetailsRequest request`.
- **Именованные контракты.** [PersonalDetailsRequest](../FitGy/DTOs/Account/ProfileDtos.cs#L23).
- **Последовательность.** Загружает целевую запись, проверяет вход и связанные данные, применяет изменения и сохраняет.
- **Связанные вызовы.** `UserManager<User>.GetUserAsync`, [CalorieCalculationService.AgeOn](../FitGy/Services/NutritionService/CalorieCalculationService.cs#L8), `UserManager<User>.UpdateAsync`, `SignInManager<User>.RefreshSignInAsync`.
- **Таблицы и поля.** `AspNetUsers` (`User` · `Id`, `UserName`, `FullName`, `BirthDate`, `Gender`), `AspNetRoles` (`IdentityRole` · `Id`), `AspNetUserRoles` (`IdentityUserRole<string>` · `UserId`, `RoleId`).
- **Операции LINQ, EF и сохранения.** `Select`.
- **Явные ветки проверки.** `Unauthorized()`, `BadRequest("Укажите корректные дату рождения и пол.")`, `BadRequest(result.Errors.Select(error => error.Description))`.
- **Результат.** `NoContent()`. В коде видны статусы 204, 400, 401.

<a id="s021"></a>

#### S021 — Поиск и список пользователей с ролями

**Урок 2.4** · средняя · 2 ч на весь урок. **Входные знания.** Уроки 2.1–2.2, LINQ-проекция.

- **Вызов.** `GET /api/admin/users` · `AdminController.ListUsers` · [исходник](../FitGy/Controllers/AdminController.cs#L25) · доступ: Admin.
- **Вход.** `string? search`, `int skip = 0`.
- **Последовательность.** Нормализует запрос и читает страницу пользователей с ролями и состоянием блокировки.
- **Таблицы и поля.** `AspNetUserRoles` (`IdentityUserRole<string>` · `UserId`, `RoleId`), `AspNetRoles` (`IdentityRole` · `Id`), `AspNetUsers` (`User` · `Id`, `UserName`, `NormalizedUserName`, `Email`, `NormalizedEmail`, `EmailConfirmed`, `LockoutEnd`, `LockoutEnabled`).
- **Операции LINQ, EF и сохранения.** `AsNoTracking`, `Where`, `Contains`, `ToArrayAsync`, `Select`, `Take`, `Skip`, `ThenBy`, `OrderBy`, `CountAsync`.
- **Результат.** Items, Total, PageSize с проекциями ролей. В коде видны статусы 200.

<a id="s022"></a>

#### S022 — Блокировка и разблокировка пользователя

**Урок 2.4** · средняя · 2 ч на весь урок. **Входные знания.** Уроки 2.1–2.2, LINQ-проекция.

- **Вызов.** `PUT /api/admin/users/{id}/access` · `AdminController.SetAccess` · [исходник](../FitGy/Controllers/AdminController.cs#L50) · доступ: Admin.
- **Вход.** `string id`, `AccessRequest request`.
- **Именованные контракты.** [AccessRequest](../FitGy/DTOs/Admin/AdminDtos.cs#L5).
- **Последовательность.** Проверяет цель операции, обновляет LockoutEnd и security stamp.
- **Связанные вызовы.** `UserManager<User>.FindByIdAsync`, `UserManager<User>.GetUserId`, `UserManager<User>.IsInRoleAsync`, `UserManager<User>.UpdateSecurityStampAsync`.
- **Таблицы и поля.** `AspNetUsers` (`User` · `Id`, `AccessFailedCount`, `LockoutEnd`, `LockoutEnabled`), `AspNetRoles` (`IdentityRole` · `Id`), `AspNetUserRoles` (`IdentityUserRole<string>` · `UserId`, `RoleId`).
- **Операции LINQ, EF и сохранения.** `Join`, `Select`.
- **Явные ветки проверки.** `NotFound()`, `Conflict("Управлять доступом администратора через этот экран нельзя.")`, `Conflict(new { error = string.Join(" ", result.Errors.Select(error => error.Description)) })`.
- **Результат.** Id и Locked. В коде видны статусы 200, 404, 409.

<a id="s023"></a>

#### S023 — Чтение продуктов

**Урок 3.1** · базовая · 3 ч на весь урок. **Входные знания.** Урок 1.2, фильтрация и CRUD.

- **Вызов.** `GET /api/product-foods` · `ProductFoodsController.GetProductFoods` · [исходник](../FitGy/Controllers/NutritionController/ProductFoodsController.cs#L23) · доступ: открытый.
- **Вход.** `string? search = null`, `string? category = null`.
- **Последовательность.** Применяет входные фильтры и правила видимости, затем материализует ответ. Точный состав проекции и сортировки разобран в указанном уроке.
- **Таблицы и поля.** `ProductFoods` (`ProductFood` · `Id`, `Name`, `Category`).
- **Операции LINQ, EF и сохранения.** `AsNoTracking`, `Where`, `Take`, `OrderBy`, `Contains`, `ToListAsync`.
- **Результат.** `Ok(products)`. В коде видны статусы 200.

<a id="s024"></a>

#### S024 — Поисковые подсказки по продуктам

**Урок 3.1** · базовая · 3 ч на весь урок. **Входные знания.** Урок 1.2, фильтрация и CRUD.

- **Вызов.** `GET /api/product-foods/suggestions` · `ProductFoodsController.GetSuggestions` · [исходник](../FitGy/Controllers/NutritionController/ProductFoodsController.cs#L41) · доступ: открытый.
- **Вход.** `string? search`.
- **Последовательность.** Применяет входные фильтры и правила видимости, затем материализует ответ. Точный состав проекции и сортировки разобран в указанном уроке.
- **Таблицы и поля.** `ProductFoods` (`ProductFood` · `Id`, `Name`, `Category`).
- **Операции LINQ, EF и сохранения.** `ToListAsync`, `Select`, `Take`, `OrderBy`, `Where`, `AsNoTracking`, `Contains`.
- **Результат.** `Ok(Array.Empty<object>())`, `Ok(products)`. В коде видны статусы 200.

<a id="s025"></a>

#### S025 — Список категорий продуктов

**Урок 3.1** · базовая · 3 ч на весь урок. **Входные знания.** Урок 1.2, фильтрация и CRUD.

- **Вызов.** `GET /api/product-foods/categories` · `ProductFoodsController.GetCategories` · [исходник](../FitGy/Controllers/NutritionController/ProductFoodsController.cs#L71) · доступ: Admin.
- **Вход.** параметров предметной области нет.
- **Последовательность.** Применяет входные фильтры и правила видимости, затем материализует ответ. Точный состав проекции и сортировки разобран в указанном уроке.
- **Таблицы и поля.** `ProductFoods` (`ProductFood` · `Id`, `Category`).
- **Операции LINQ, EF и сохранения.** `ToArrayAsync`, `OrderBy`, `Distinct`, `Select`, `AsNoTracking`.
- **Результат.** `Ok(await _context.ProductFoods.AsNoTracking().Select(product => product.Category)`. В коде видны статусы 200.

<a id="s026"></a>

#### S026 — Чтение продукта

**Урок 3.1** · базовая · 3 ч на весь урок. **Входные знания.** Урок 1.2, фильтрация и CRUD.

- **Вызов.** `GET /api/product-foods/{id:int}` · `ProductFoodsController.GetProductFoodById` · [исходник](../FitGy/Controllers/NutritionController/ProductFoodsController.cs#L76) · доступ: открытый.
- **Вход.** `int id`.
- **Последовательность.** Сужает выборку до указанного ID, проверяет отсутствие записи и возвращает её проекцию.
- **Таблицы и поля.** `ProductFoods` (`ProductFood` · `Id`).
- **Операции LINQ, EF и сохранения.** `FirstOrDefaultAsync`, `AsNoTracking`.
- **Явные ветки проверки.** `NotFound("Продукт питания не найден")`.
- **Результат.** `Ok(product)`. В коде видны статусы 200, 404.

<a id="s027"></a>

#### S027 — Создание продукта

**Урок 3.1** · базовая · 3 ч на весь урок. **Входные знания.** Урок 1.2, фильтрация и CRUD.

- **Вызов.** `POST /api/product-foods` · `ProductFoodsController.CreateProductFood` · [исходник](../FitGy/Controllers/NutritionController/ProductFoodsController.cs#L92) · доступ: Admin.
- **Вход.** `ProductFoodRequest request`.
- **Именованные контракты.** [ProductFoodRequest](../FitGy/DTOs/Nutrition/ProductFoodsDtos.cs#L5).
- **Последовательность.** Проверяет входные данные и ссылки, создаёт запись с прикладными ограничениями и сохраняет её в EF Core.
- **Таблицы и поля.** `ProductFoods` (`ProductFood` · `Id`, `Name`, `Category`, `Calories`, `Proteins`, `Fats`, `Carbohydrates`).
- **Операции LINQ, EF и сохранения.** `Add`, `SaveChangesAsync`.
- **Результат.** HTTP 201 с результатом из действия контроллера. В коде видны статусы 201.

<a id="s028"></a>

#### S028 — Изменение продукта

**Урок 3.1** · базовая · 3 ч на весь урок. **Входные знания.** Урок 1.2, фильтрация и CRUD.

- **Вызов.** `PUT /api/product-foods/{id:int}` · `ProductFoodsController.UpdateProductFood` · [исходник](../FitGy/Controllers/NutritionController/ProductFoodsController.cs#L117) · доступ: Admin.
- **Вход.** `int id`, `ProductFoodRequest request`.
- **Именованные контракты.** [ProductFoodRequest](../FitGy/DTOs/Nutrition/ProductFoodsDtos.cs#L5).
- **Последовательность.** Загружает целевую запись, проверяет вход и связанные данные, применяет изменения и сохраняет.
- **Таблицы и поля.** `ProductFoods` (`ProductFood` · `Id`, `Name`, `Category`, `Calories`, `Proteins`, `Fats`, `Carbohydrates`).
- **Операции LINQ, EF и сохранения.** `FirstOrDefaultAsync`, `SaveChangesAsync`.
- **Явные ветки проверки.** `NotFound("Продукт питания не найден")`.
- **Результат.** `Ok(product)`. В коде видны статусы 200, 404.

<a id="s029"></a>

#### S029 — Удаление продукта

**Урок 3.1** · базовая · 3 ч на весь урок. **Входные знания.** Урок 1.2, фильтрация и CRUD.

- **Вызов.** `DELETE /api/product-foods/{id:int}` · `ProductFoodsController.DeleteProductFood` · [исходник](../FitGy/Controllers/NutritionController/ProductFoodsController.cs#L143) · доступ: Admin.
- **Вход.** `int id`.
- **Последовательность.** Проверяет существование и допустимость удаления с учётом владельца, состояния и связей, затем удаляет запись.
- **Таблицы и поля.** `ProductFoods` (`ProductFood` · `Id`), `MealItems` (`MealItem` · `Id`, `ProductFoodId`), `RecipeIngredients` (`RecipeIngredient` · `Id`, `ProductFoodId`), `NutritionSettings` (`NutritionSettings` · `UserId`, `PreferredProductIds`, `ExcludedProductIds`).
- **Операции LINQ, EF и сохранения.** `FirstOrDefaultAsync`, `AnyAsync`, `Contains`, `Remove`, `SaveChangesAsync`.
- **Явные ветки проверки.** `NotFound("Продукт питания не найден")`, `Conflict("Нельзя удалить продукт, который используется в приёмах пищи")`, `Conflict("Продукт используется в составе рецепта")`, `Conflict("Продукт используется в настройках питания пользователя.")`, `Conflict("Продукт используется в справочнике, правилах импорта или сохранённых запасах.")`.
- **Результат.** `NoContent()`. В коде видны статусы 204, 404, 409.

<a id="s030"></a>

#### S030 — Чтение рецептов

**Урок 3.2** · средняя · 3 ч на весь урок. **Входные знания.** Урок 3.1, nullable FK и проекции.

- **Вызов.** `GET /api/recepts` · `ReceptsController.GetRecepts` · [исходник](../FitGy/Controllers/NutritionController/ReceptsController.cs#L28) · доступ: открытый.
- **Вход.** `string? search = null`, `int page = 1`, `int pageSize = 30`.
- **Именованные контракты.** [ReceptResponse](../FitGy/DTOs/Nutrition/ReceptsDtos.cs#L42), [RecipeIngredientResponse](../FitGy/DTOs/Nutrition/ReceptsDtos.cs#L31).
- **Последовательность.** Применяет входные фильтры и правила видимости, затем материализует ответ. Точный состав проекции и сортировки разобран в указанном уроке.
- **Методы контроллера.** `ProjectRecepts`.
- **Таблицы и поля.** `Recepts` (`Recept` · `Id`, `SourceCategory`, `Name`, `Description`, `CookingMethod`, `CookingTimeMinutes`, `Servings`, `Calories`, `Proteins`, `Fats`, `Carbohydrates`), `RecipeIngredients` (`RecipeIngredient` · `Id`, `Name`, `Quantity`, `QuantityMax`, `Unit`, `ReceptId`, `ProductFoodId`), `ProductFoods` (`ProductFood` · `Id`, `Name`, `Calories`, `Proteins`, `Fats`, `Carbohydrates`).
- **Операции LINQ, EF и сохранения.** `AsNoTracking`, `Where`, `Contains`, `Take`, `Skip`, `ThenBy`, `OrderBy`, `ToListAsync`, `Select`, `FirstOrDefault`.
- **Результат.** `Ok(recepts)`. В коде видны статусы 200.

<a id="s031"></a>

#### S031 — Чтение рецепта

**Урок 3.2** · средняя · 3 ч на весь урок. **Входные знания.** Урок 3.1, nullable FK и проекции.

- **Вызов.** `GET /api/recepts/{id:int}` · `ReceptsController.GetReceptById` · [исходник](../FitGy/Controllers/NutritionController/ReceptsController.cs#L50) · доступ: открытый.
- **Вход.** `int id`.
- **Именованные контракты.** [ReceptResponse](../FitGy/DTOs/Nutrition/ReceptsDtos.cs#L42), [RecipeIngredientResponse](../FitGy/DTOs/Nutrition/ReceptsDtos.cs#L31).
- **Последовательность.** Сужает выборку до указанного ID, проверяет отсутствие записи и возвращает её проекцию.
- **Методы контроллера.** `ProjectRecepts`.
- **Таблицы и поля.** `Recepts` (`Recept` · `Id`, `SourceCategory`, `Name`, `Description`, `CookingMethod`, `CookingTimeMinutes`, `Servings`, `Calories`, `Proteins`, `Fats`, `Carbohydrates`), `RecipeIngredients` (`RecipeIngredient` · `Id`, `Name`, `Quantity`, `QuantityMax`, `Unit`, `ReceptId`, `ProductFoodId`), `ProductFoods` (`ProductFood` · `Id`, `Name`, `Calories`, `Proteins`, `Fats`, `Carbohydrates`).
- **Операции LINQ, EF и сохранения.** `Where`, `AsNoTracking`, `FirstOrDefaultAsync`, `Select`, `OrderBy`, `FirstOrDefault`.
- **Явные ветки проверки.** `NotFound("Рецепт не найден")`.
- **Результат.** `Ok(recept)`. В коде видны статусы 200, 404.

<a id="s032"></a>

#### S032 — Изменение рецепта

**Урок 3.2** · средняя · 3 ч на весь урок. **Входные знания.** Урок 3.1, nullable FK и проекции.

- **Вызов.** `PUT /api/recepts/{id:int}` · `ReceptsController.UpdateRecept` · [исходник](../FitGy/Controllers/NutritionController/ReceptsController.cs#L143) · доступ: Admin.
- **Вход.** `int id`, `UpdateReceptRequest request`.
- **Именованные контракты.** [UpdateReceptRequest](../FitGy/DTOs/Nutrition/ReceptsDtos.cs#L14), [RecipeIngredientRequest](../FitGy/DTOs/Nutrition/ReceptsDtos.cs#L5).
- **Последовательность.** Загружает целевую запись, проверяет вход и связанные данные, применяет изменения и сохраняет.
- **Методы контроллера.** `ValidateRecipe`, `InvalidIngredients`, `FindIngredientProducts`, `BuildIngredients`, `ApplyRecipe`.
- **Таблицы и поля.** `Recepts` (`Recept` · `Id`, `SourceCategory`, `Name`, `Description`, `CookingMethod`, `CookingTimeMinutes`, `Servings`, `Calories`, `Proteins`, `Fats`, `Carbohydrates`), `RecipeIngredients` (`RecipeIngredient` · `Id`, `Name`, `Quantity`, `QuantityMax`, `Unit`, `ReceptId`, `ProductFoodId`), `ProductFoods` (`ProductFood` · `Id`, `Name`, `Calories`, `Proteins`, `Fats`, `Carbohydrates`).
- **Операции LINQ, EF и сохранения.** `FirstOrDefaultAsync`, `ToListAsync`, `Where`, `RemoveRange`, `AddRange`, `SaveChangesAsync`, `Any`, `Distinct`, `Select`, `ToDictionaryAsync`, `Contains`.
- **Явные ветки проверки.** `BadRequest(error)`, `NotFound("Рецепт не найден")`, `BadRequest("Проверьте названия и количество ингредиентов")`, `BadRequest("Один или несколько продуктов не найдены")`.
- **Результат.** `Ok(new { message = "Рецепт успешно обновлён", recept.Id, recept.Name, IngredientsCount = ingredientsCount })`. В коде видны статусы 200, 400, 404.

<a id="s033"></a>

#### S033 — Удаление рецепта

**Урок 3.2** · средняя · 3 ч на весь урок. **Входные знания.** Урок 3.1, nullable FK и проекции.

- **Вызов.** `DELETE /api/recepts/{id:int}` · `ReceptsController.DeleteRecept` · [исходник](../FitGy/Controllers/NutritionController/ReceptsController.cs#L168) · доступ: Admin.
- **Вход.** `int id`.
- **Последовательность.** Проверяет существование и допустимость удаления с учётом владельца, состояния и связей, затем удаляет запись.
- **Таблицы и поля.** `Recepts` (`Recept` · `Id`), `MealItems` (`MealItem` · `Id`, `ReceptId`).
- **Операции LINQ, EF и сохранения.** `FirstOrDefaultAsync`, `AnyAsync`, `Remove`, `SaveChangesAsync`.
- **Явные ветки проверки.** `NotFound("Рецепт не найден")`, `Conflict("Рецепт используется в приёме пищи")`.
- **Результат.** `NoContent()`. В коде видны статусы 204, 404, 409.

<a id="s034"></a>

#### S034 — Перевод диапазона ингредиента в граммы

**Урок 3.3** · средняя · 4 ч на весь урок. **Входные знания.** Урок 3.2, decimal, левый JOIN.

- **Точка входа.** [FitGy/Services/NutritionService/IngredientWeightService.cs](../FitGy/Services/NutritionService/IngredientWeightService.cs) · `GetAverageWeightInGramsAsync → NormalizeUnit → ProductUnitConversions` · внутренний запуск.
- **Разбор.** Алгоритм, данные, проверки, практический пример и вопросы приведены в уроке 3.3.

<a id="s035"></a>

#### S035 — Пересчёт пищевой ценности рецепта

**Урок 3.3** · средняя · 4 ч на весь урок. **Входные знания.** Урок 3.2, decimal, левый JOIN.

- **Вызов.** `GET /api/recepts/{id:int}/nutrition` · `ReceptsController.GetRecipeNutrition` · [исходник](../FitGy/Controllers/NutritionController/ReceptsController.cs#L191) · доступ: открытый.
- **Вход.** `int id`.
- **Именованные контракты.** [RecipeNutritionResult](../FitGy/Services/NutritionService/RecipeNutritionService.cs#L160), [RecipeComposition](../FitGy/Services/NutritionService/RecipeNutritionService.cs#L9), [RecipeIngredientDetails](../FitGy/Services/NutritionService/RecipeNutritionService.cs#L7).
- **Последовательность.** Загружает рецепт и состав левым JOIN, переводит количество в граммы и собирает исходное и пересчитанное КБЖУ.
- **Связанные вызовы.** [RecipeNutritionService.CalculateAsync](../FitGy/Services/NutritionService/RecipeNutritionService.cs#L24), [RecipeNutritionService.LoadAsync](../FitGy/Services/NutritionService/RecipeNutritionService.cs#L32), [RecipeNutritionService.LoadIngredientsAsync](../FitGy/Services/NutritionService/RecipeNutritionService.cs#L41), [RecipeNutritionService.CalculateAsync](../FitGy/Services/NutritionService/RecipeNutritionService.cs#L52), [IngredientWeightService.GetAverageWeightInGramsAsync](../FitGy/Services/NutritionService/IngredientWeightService.cs#L17), [IngredientWeightService.NormalizeUnit](../FitGy/Services/NutritionService/IngredientWeightService.cs#L66).
- **Таблицы и поля.** `Recepts` (`Recept` · `Id`, `Name`, `Servings`, `Calories`, `Proteins`, `Fats`, `Carbohydrates`), `RecipeIngredients` (`RecipeIngredient` · `Id`, `Name`, `Quantity`, `QuantityMax`, `Unit`, `ReceptId`, `ProductFoodId`), `ProductFoods` (`ProductFood` · `Id`, `Name`, `Calories`, `Proteins`, `Fats`, `Carbohydrates`), `ProductUnitConversions` (`ProductUnitConversion` · `Id`, `ProductFoodId`, `Unit`, `GramsPerUnit`).
- **Операции LINQ, EF и сохранения.** `SingleOrDefaultAsync`, `AsNoTracking`, `ToListAsync`, `Contains`, `ToLookup`, `Add`.
- **Явные ветки проверки.** `NotFound("Рецепт не найден")`.
- **Результат.** `Ok(result)`. В коде видны статусы 200, 404.

<a id="s036"></a>

#### S036 — Расчёт суточной нормы без записи

**Урок 3.4** · средняя · 4 ч на весь урок. **Входные знания.** Уроки 2.3 и 3.1, LINQ join, округление.

- **Вызов.** `GET /api/calories/calculate` · `CaloriesController.Calculate` · [исходник](../FitGy/Controllers/NutritionController/CaloriesController.cs#L27) · доступ: вход.
- **Вход.** `string goal = "maintenance"`.
- **Именованные контракты.** [CalorieCalculationResult](../FitGy/DTOs/Nutrition/CalorieCalculationResult.cs#L3).
- **Последовательность.** Читает профиль с аккаунтом и частоту из анкеты, нормализует цель и вычисляет норму через TryCalculate.
- **Связанные вызовы.** [CalorieCalculationService.TryCalculate](../FitGy/Services/NutritionService/CalorieCalculationService.cs#L14), [CalorieCalculationService.AgeOn](../FitGy/Services/NutritionService/CalorieCalculationService.cs#L8).
- **Таблицы и поля.** `ProfileUsers` (`ProfileUser` · `Id`, `Height`, `Weight`, `TrainingFrequency`, `UserId`), `AspNetUsers` (`User` · `Id`, `BirthDate`, `Gender`), `TrainingSettings` (`TrainingSettings` · `UserId`, `DaysPerWeek`).
- **Операции LINQ, EF и сохранения.** `FirstOrDefaultAsync`, `AsNoTracking`, `SingleOrDefaultAsync`, `Select`, `Where`.
- **Явные ветки проверки.** `Unauthorized()`, `NotFound("Профиль пользователя не найден")`, `BadRequest(error)`.
- **Результат.** цель, возраст, BMR, коэффициент активности, поддержание, суточная норма и БЖУ. В коде видны статусы 200, 400, 401, 404.

<a id="s037"></a>

#### S037 — Чтение настроек питания

**Урок 3.4** · средняя · 4 ч на весь урок. **Входные знания.** Уроки 2.3 и 3.1, LINQ join, округление.

- **Вызов.** `GET /api/nutrition-settings` · `NutritionSettingsController.Get` · [исходник](../FitGy/Controllers/NutritionController/NutritionSettingsController.cs#L19) · доступ: вход.
- **Вход.** параметров предметной области нет.
- **Последовательность.** Применяет входные фильтры и правила видимости, затем материализует ответ. Точный состав проекции и сортировки разобран в указанном уроке.
- **Методы контроллера.** `ToResponse`.
- **Таблицы и поля.** `NutritionSettings` (`NutritionSettings` · `UserId`, `Goal`, `ActivityLevel`, `PreferredProductIds`, `ExcludedProductIds`, `DailyCalories`, `Proteins`, `Fats`, `Carbohydrates`, `CalculatedTime`).
- **Операции LINQ, EF и сохранения.** `SingleOrDefaultAsync`, `AsNoTracking`.
- **Явные ветки проверки.** `Unauthorized()`.
- **Результат.** `settings == null ? NotFound() : Ok(ToResponse(settings))`. В коде видны статусы 200, 401, 404.

<a id="s038"></a>

#### S038 — Проверка и сохранение настроек питания

**Урок 3.4** · средняя · 4 ч на весь урок. **Входные знания.** Уроки 2.3 и 3.1, LINQ join, округление.

- **Вызов.** `PUT /api/nutrition-settings` · `NutritionSettingsController.Save` · [исходник](../FitGy/Controllers/NutritionController/NutritionSettingsController.cs#L32) · доступ: вход.
- **Вход.** `NutritionSettingsRequest request`.
- **Именованные контракты.** [NutritionSettingsRequest](../FitGy/DTOs/Nutrition/NutritionSettingsDtos.cs#L5), [CalorieCalculationResult](../FitGy/DTOs/Nutrition/CalorieCalculationResult.cs#L3).
- **Последовательность.** Проверяет условия вызова, выполняет операции из списка ниже и формирует ответ. Правила перехода и граничные случаи разобраны в уроке.
- **Связанные вызовы.** [CalorieCalculationService.TryCalculate](../FitGy/Services/NutritionService/CalorieCalculationService.cs#L14), [CalorieCalculationService.AgeOn](../FitGy/Services/NutritionService/CalorieCalculationService.cs#L8).
- **Методы контроллера.** `ToResponse`.
- **Таблицы и поля.** `ProfileUsers` (`ProfileUser` · `Id`, `Height`, `Weight`, `TrainingFrequency`, `UserId`), `AspNetUsers` (`User` · `Id`, `BirthDate`, `Gender`), `TrainingSettings` (`TrainingSettings` · `UserId`, `Goal`, `DaysPerWeek`), `ProductFoods` (`ProductFood` · `Id`, `Proteins`, `Fats`, `Carbohydrates`), `NutritionSettings` (`NutritionSettings` · `UserId`, `Goal`, `ActivityLevel`, `PreferredProductIds`, `ExcludedProductIds`, `DailyCalories`, `Proteins`, `Fats`, `Carbohydrates`, `CalculatedTime`).
- **Операции LINQ, EF и сохранения.** `SingleOrDefaultAsync`, `AsNoTracking`, `Select`, `Where`, `Distinct`, `Any`, `CountAsync`, `Contains`, `ExecuteSqlInterpolatedAsync`.
- **Явные ветки проверки.** `Unauthorized()`, `BadRequest("Сначала заполните профиль.")`, `BadRequest(error)`, `BadRequest("Продукт не может одновременно находиться в предпочтениях и ограничениях.")`, `BadRequest("Некоторые продукты отсутствуют в справочнике.")`.
- **Результат.** `Ok(ToResponse(new NutritionSettings`. В коде видны статусы 200, 400, 401.

<a id="s039"></a>

#### S039 — Чтение допустимых рецептов списком или по ID

**Урок 4.1** · средняя · 4 ч на весь урок. **Входные знания.** Уроки 3.2–3.4, HashSet и lookup.

- **Вызов.** `GET /api/meal-plans/recipe-candidates` / `GET /api/meal-plans/recipe-candidates/{recipeId:int}` · `MealPlanGenerationController.GetCandidates` · [исходник](../FitGy/Controllers/NutritionController/MealPlanGenerationController.cs#L194) · доступ: вход.
- **Вход.** `int? recipeId = null`.
- **Именованные контракты.** [PlanningRecipe](../FitGy/Services/NutritionService/RecipePlanningService.cs#L9), [RecipeIngredientDetails](../FitGy/Services/NutritionService/RecipeNutritionService.cs#L7), [RecipeNutritionResult](../FitGy/Services/NutritionService/RecipeNutritionService.cs#L160), [NutritionValues](../FitGy/Services/NutritionService/RecipeNutritionService.cs#L149), [RecipeComposition](../FitGy/Services/NutritionService/RecipeNutritionService.cs#L9).
- **Последовательность.** Читает личные настройки, затем возвращает общий список допущенных рецептов либо детальный состав по ID.
- **Связанные вызовы.** [RecipePlanningService.GetCandidatesAsync](../FitGy/Services/NutritionService/RecipePlanningService.cs#L38), [RecipeNutritionService.LoadIngredientsAsync](../FitGy/Services/NutritionService/RecipeNutritionService.cs#L41), [RecipeNutritionService.CalculateAsync](../FitGy/Services/NutritionService/RecipeNutritionService.cs#L52), [IngredientWeightService.GetAverageWeightInGramsAsync](../FitGy/Services/NutritionService/IngredientWeightService.cs#L17), [IngredientWeightService.NormalizeUnit](../FitGy/Services/NutritionService/IngredientWeightService.cs#L66), [RecipePlanningService.Prepare](../FitGy/Services/NutritionService/RecipePlanningService.cs#L89), [DishClassification.Kind](../FitGy/Services/NutritionService/DishClassification.cs#L7), [DishClassification.MealTypes](../FitGy/Services/NutritionService/DishClassification.cs#L28), [RecipePlanningService.Allows](../FitGy/Services/NutritionService/RecipePlanningService.cs#L26), [MealPlanBuilder.Scale](../FitGy/Services/NutritionService/MealPlanBuilder.cs#L243), [DishClassification.Role](../FitGy/Services/NutritionService/DishClassification.cs#L38), [RecipePlanningService.LoadTeaAsync](../FitGy/Services/NutritionService/RecipePlanningService.cs#L73), [RecipePlanningService.GetCandidateAsync](../FitGy/Services/NutritionService/RecipePlanningService.cs#L58), [RecipeNutritionService.LoadAsync](../FitGy/Services/NutritionService/RecipeNutritionService.cs#L32).
- **Таблицы и поля.** `NutritionSettings` (`NutritionSettings` · `UserId`, `ExcludedProductIds`, `Proteins`, `Fats`, `Carbohydrates`), `Recepts` (`Recept` · `Id`, `SourceCategory`, `Name`, `CookingMethod`, `Servings`, `Calories`, `Proteins`, `Fats`, `Carbohydrates`), `RecipeIngredients` (`RecipeIngredient` · `Id`, `Name`, `Quantity`, `QuantityMax`, `Unit`, `ReceptId`, `ProductFoodId`), `ProductFoods` (`ProductFood` · `Id`, `Name`, `Calories`, `Proteins`, `Fats`, `Carbohydrates`), `ProductUnitConversions` (`ProductUnitConversion` · `Id`, `ProductFoodId`, `Unit`, `GramsPerUnit`).
- **Операции LINQ, EF и сохранения.** `SingleOrDefaultAsync`, `AsNoTracking`, `ToListAsync`, `OrderBy`, `Select`, `Add`, `Contains`, `ToLookup`, `Any`, `Sum`, `ToHashSet`.
- **Явные ветки проверки.** `Unauthorized()`, `Conflict("Сначала сохраните настройки питания.")`.
- **Результат.** `Ok(await recipePlanning.GetCandidatesAsync(settings, cancellationToken))`, `recipe == null ? NotFound() : Ok(new`. В коде видны статусы 200, 401, 404, 409.

<a id="s040"></a>

#### S040 — Подбор многокомпонентного меню и улучшение порций

**Урок 4.2** · высокая · 7 ч на весь урок. **Входные знания.** Урок 4.1, LINQ группировка и функции оценки.

- **Точка входа.** [FitGy/Services/NutritionService/MealPlanBuilder.cs](../FitGy/Services/NutritionService/MealPlanBuilder.cs) · `Build → Slots/Components → ChooseMenu/Diverse/Portions/Distance → ImproveDay` · внутренний запуск.
- **Разбор.** Алгоритм, данные, проверки, практический пример и вопросы приведены в уроке 4.2.

<a id="s041"></a>

#### S041 — Снимок блюда и чтение старых данных

**Урок 4.3** · высокая · 5 ч на весь урок. **Входные знания.** Уроки 4.1–4.2 и транзакции.

- **Точка входа.** [FitGy/Services/NutritionService/MealSnapshotService.cs](../FitGy/Services/NutritionService/MealSnapshotService.cs) · `Apply/CreateSnapshot/AddIngredients → MealSnapshotHydrator.LoadPlanItemsAsync/HydrateItemsAsync → MealPlanResponseService.From` · внутренний запуск.
- **Разбор.** Алгоритм, данные, проверки, практический пример и вопросы приведены в уроке 4.3.

<a id="s042"></a>

#### S042 — Генерация и сохранение плана питания

**Урок 4.3** · высокая · 5 ч на весь урок. **Входные знания.** Уроки 4.1–4.2 и транзакции.

- **Вызов.** `POST /api/meal-plans/generate` · `MealPlanGenerationController.Generate` · [исходник](../FitGy/Controllers/NutritionController/MealPlanGenerationController.cs#L23) · доступ: вход.
- **Вход.** `MealPlanGenerationRequest request`.
- **Именованные контракты.** [MealPlanGenerationRequest](../FitGy/DTOs/Nutrition/MealPlanGenerationRequest.cs#L5), [MealItemSnapshot](../FitGy/Services/NutritionService/MealSnapshotService.cs#L7), [CalorieCalculationResult](../FitGy/DTOs/Nutrition/CalorieCalculationResult.cs#L3), [MealPlanDaysResponse](../FitGy/DTOs/Nutrition/MealPlanDaysResponse.cs#L44), [MealPlanDayResponse](../FitGy/DTOs/Nutrition/MealPlanDaysResponse.cs#L5), [MealPlanMealResponse](../FitGy/DTOs/Nutrition/MealPlanDaysResponse.cs#L13), [MealPlanDishResponse](../FitGy/DTOs/Nutrition/MealPlanDaysResponse.cs#L24), [MealPlanIngredientResponse](../FitGy/DTOs/Nutrition/MealPlanDaysResponse.cs#L37), [NutritionValues](../FitGy/Services/NutritionService/RecipeNutritionService.cs#L149), [PlanningRecipe](../FitGy/Services/NutritionService/RecipePlanningService.cs#L9), [RecipeNutritionResult](../FitGy/Services/NutritionService/RecipeNutritionService.cs#L160), [Result](../FitGy/Services/NutritionService/MealPlanBuilder.cs#L12), [Slot](../FitGy/Services/NutritionService/MealPlanBuilder.cs#L7), [Menu](../FitGy/Services/NutritionService/MealPlanBuilder.cs#L10), [Component](../FitGy/Services/NutritionService/MealPlanBuilder.cs#L8).
- **Последовательность.** Проверяет профиль и анкету, пересчитывает цель, блокирует генерацию владельца, подбирает меню, защищает отмеченную историю и сохраняет план со снимками.
- **Связанные вызовы.** [CalorieCalculationService.TryCalculate](../FitGy/Services/NutritionService/CalorieCalculationService.cs#L14), [CalorieCalculationService.AgeOn](../FitGy/Services/NutritionService/CalorieCalculationService.cs#L8), [MealAccess.VisibleTo](../FitGy/Data/MealAccess.cs#L14), [MealSnapshotHydrator.LoadPlanItemsAsync](../FitGy/Services/NutritionService/MealSnapshotHydrator.cs#L9), [MealSnapshotHydrator.HydrateItemsAsync](../FitGy/Services/NutritionService/MealSnapshotHydrator.cs#L45), [RecipeNutritionService.LoadIngredientsAsync](../FitGy/Services/NutritionService/RecipeNutritionService.cs#L41), [RecipeNutritionService.CalculateAsync](../FitGy/Services/NutritionService/RecipeNutritionService.cs#L52), [MealSnapshotService.Apply](../FitGy/Services/NutritionService/MealSnapshotService.cs#L11), [MealSnapshotService.CreateSnapshot](../FitGy/Services/NutritionService/MealSnapshotService.cs#L41), [MealPlanResponseService.From](../FitGy/Services/NutritionService/MealPlanResponseService.cs#L8), [MealPlanResponseService.ToDish](../FitGy/Services/NutritionService/MealPlanResponseService.cs#L80), [MealPlanBuilder.Scale](../FitGy/Services/NutritionService/MealPlanBuilder.cs#L243), [MealSnapshotService.Nutrition](../FitGy/Services/NutritionService/MealSnapshotService.cs#L72), [MealSnapshotService.Sum](../FitGy/Services/NutritionService/MealSnapshotService.cs#L77), [MealPlanResponseService.GetBalanceWarnings](../FitGy/Services/NutritionService/MealPlanResponseService.cs#L140), [MealPlanResponseService.IsOutside](../FitGy/Services/NutritionService/MealPlanResponseService.cs#L173), [RecipePlanningService.GetCandidatesAsync](../FitGy/Services/NutritionService/RecipePlanningService.cs#L38), [RecipePlanningService.Prepare](../FitGy/Services/NutritionService/RecipePlanningService.cs#L89), [DishClassification.Kind](../FitGy/Services/NutritionService/DishClassification.cs#L7), [DishClassification.MealTypes](../FitGy/Services/NutritionService/DishClassification.cs#L28), [RecipePlanningService.Allows](../FitGy/Services/NutritionService/RecipePlanningService.cs#L26), [DishClassification.Role](../FitGy/Services/NutritionService/DishClassification.cs#L38), [RecipePlanningService.LoadTeaAsync](../FitGy/Services/NutritionService/RecipePlanningService.cs#L73), [MealPlanBuilder.Build](../FitGy/Services/NutritionService/MealPlanBuilder.cs#L14), [MealPlanBuilder.Slots](../FitGy/Services/NutritionService/MealPlanBuilder.cs#L230), [MealPlanBuilder.SelectDrink](../FitGy/Services/NutritionService/MealPlanBuilder.cs#L166), [MealPlanBuilder.PreferenceCost](../FitGy/Services/NutritionService/MealPlanBuilder.cs#L161), [MealPlanBuilder.Subtract](../FitGy/Services/NutritionService/MealPlanBuilder.cs#L247), [MealPlanBuilder.ChooseMenu](../FitGy/Services/NutritionService/MealPlanBuilder.cs#L65), [MealPlanBuilder.Components](../FitGy/Services/NutritionService/MealPlanBuilder.cs#L112), [MealPlanBuilder.Kind](../FitGy/Services/NutritionService/MealPlanBuilder.cs#L109), [MealPlanBuilder.Diverse](../FitGy/Services/NutritionService/MealPlanBuilder.cs#L152), [MealPlanBuilder.Portions](../FitGy/Services/NutritionService/MealPlanBuilder.cs#L179), [MealPlanBuilder.Distance](../FitGy/Services/NutritionService/MealPlanBuilder.cs#L238), [MealPlanBuilder.Delta](../FitGy/Services/NutritionService/MealPlanBuilder.cs#L242), [MealPlanBuilder.Add](../FitGy/Services/NutritionService/MealPlanBuilder.cs#L245), [MealPlanBuilder.ImproveDay](../FitGy/Services/NutritionService/MealPlanBuilder.cs#L201), [MealSnapshotService.AddIngredients](../FitGy/Services/NutritionService/MealSnapshotService.cs#L58).
- **Методы контроллера.** `GetDays`.
- **Таблицы и поля.** `NutritionSettings` (`NutritionSettings` · `UserId`, `Goal`, `ActivityLevel`, `PreferredProductIds`, `ExcludedProductIds`, `DailyCalories`, `Proteins`, `Fats`, `Carbohydrates`), `ProfileUsers` (`ProfileUser` · `Id`, `Height`, `Weight`, `TrainingFrequency`, `UserId`), `AspNetUsers` (`User` · `Id`, `BirthDate`, `Gender`), `TrainingSettings` (`TrainingSettings` · `UserId`, `Goal`, `DaysPerWeek`), `MealPlans` (`MealPlan` · `Id`, `Goal`, `DailyCalories`, `Proteins`, `Fats`, `Carbohydrates`, `StartDate`, `EndDate`, `Status`, `UserId`, `GenerationKey`), `Meals` (`Meal` · `Id`, `MealType`, `Time`, `Date`, `ConsumptionStatus`, `MarkedTime`, `MealPlanId`), `MealItems` (`MealItem` · `Id`, `Quantity`, `PlannedRecipeName`, `PlannedCookingMethod`, `GramsPerPortion`, `CaloriesPerPortion`, `ProteinsPerPortion`, `FatsPerPortion`, `CarbohydratesPerPortion`, `MealId`, `ProductFoodId`), `MealItemIngredients` (`MealItemIngredient` · `Id`, `MealItemId`, `Position`, `ProductId`, `Name`, `GramsPerPortion`, `CaloriesPer100Grams`, `ProteinsPer100Grams`, `FatsPer100Grams`, `CarbohydratesPer100Grams`), `Recepts` (`Recept` · `Id`, `SourceCategory`, `Name`, `CookingMethod`, `Servings`, `Calories`, `Proteins`, `Fats`, `Carbohydrates`), `ProductFoods` (`ProductFood` · `Id`, `Name`, `Calories`, `Proteins`, `Fats`, `Carbohydrates`).
- **Операции LINQ, EF и сохранения.** `SingleOrDefaultAsync`, `AsNoTracking`, `Select`, `Where`, `BeginTransactionAsync`, `ExecuteSqlInterpolatedAsync`, `FirstOrDefaultAsync`, `CommitAsync`, `ToListAsync`, `AnyAsync`, `Any`, `ExecuteDeleteAsync`, `Remove`, `Add`, `SaveChangesAsync`, `GroupBy`, `AddRange`, `FirstOrDefault`, `Contains`, `ToLookup`, `SelectMany`, `Distinct`, `ToDictionaryAsync`, `Sum`, `ThenBy`, `OrderBy`, `ToHashSet`, `Count`, `ThenByDescending`, `Min`, `Take`, `First`.
- **Явные ветки проверки.** `BadRequest("Продолжительность должна составлять 7, 14 или 28 дней.")`, `BadRequest("Укажите дату начала, допустимую для выбранной продолжительности.")`, `BadRequest("Нельзя создавать план питания задним числом.")`, `Unauthorized()`, `Conflict(new { code = "nutrition_settings_required", message = "Сначала сохраните настройки питания." })`, `BadRequest("Цель запроса должна совпадать с сохранённой целью питания.")`, `Conflict("Сначала заполните профиль.")`, `Conflict(calculationError)`.
- **Результат.** 201 с новым `MealPlanDaysResponse` или 200 при повторе с тем же ключом. В коде видны статусы 200, 201, 400, 401, 404, 409.

<a id="s043"></a>

#### S043 — Чтение плана питания по дням

**Урок 4.3** · высокая · 5 ч на весь урок. **Входные знания.** Уроки 4.1–4.2 и транзакции.

- **Вызов.** `GET /api/meal-plans/{id:int}/days` · `MealPlanGenerationController.GetDays` · [исходник](../FitGy/Controllers/NutritionController/MealPlanGenerationController.cs#L178) · доступ: вход.
- **Вход.** `int id`.
- **Именованные контракты.** [MealItemSnapshot](../FitGy/Services/NutritionService/MealSnapshotService.cs#L7), [RecipeIngredientDetails](../FitGy/Services/NutritionService/RecipeNutritionService.cs#L7), [RecipeNutritionResult](../FitGy/Services/NutritionService/RecipeNutritionService.cs#L160), [MealPlanDaysResponse](../FitGy/DTOs/Nutrition/MealPlanDaysResponse.cs#L44), [MealPlanDayResponse](../FitGy/DTOs/Nutrition/MealPlanDaysResponse.cs#L5), [MealPlanMealResponse](../FitGy/DTOs/Nutrition/MealPlanDaysResponse.cs#L13), [MealPlanDishResponse](../FitGy/DTOs/Nutrition/MealPlanDaysResponse.cs#L24), [MealPlanIngredientResponse](../FitGy/DTOs/Nutrition/MealPlanDaysResponse.cs#L37), [NutritionValues](../FitGy/Services/NutritionService/RecipeNutritionService.cs#L149).
- **Последовательность.** Фильтрует план по владельцу, загружает приёмы и снимки, собирает иерархию дней.
- **Связанные вызовы.** [MealAccess.VisibleTo](../FitGy/Data/MealAccess.cs#L14), [MealSnapshotHydrator.LoadPlanItemsAsync](../FitGy/Services/NutritionService/MealSnapshotHydrator.cs#L9), [MealSnapshotHydrator.HydrateItemsAsync](../FitGy/Services/NutritionService/MealSnapshotHydrator.cs#L45), [RecipeNutritionService.LoadIngredientsAsync](../FitGy/Services/NutritionService/RecipeNutritionService.cs#L41), [RecipeNutritionService.CalculateAsync](../FitGy/Services/NutritionService/RecipeNutritionService.cs#L52), [IngredientWeightService.GetAverageWeightInGramsAsync](../FitGy/Services/NutritionService/IngredientWeightService.cs#L17), [MealSnapshotService.Apply](../FitGy/Services/NutritionService/MealSnapshotService.cs#L11), [MealSnapshotService.CreateSnapshot](../FitGy/Services/NutritionService/MealSnapshotService.cs#L41), [MealPlanResponseService.From](../FitGy/Services/NutritionService/MealPlanResponseService.cs#L8), [MealPlanResponseService.ToDish](../FitGy/Services/NutritionService/MealPlanResponseService.cs#L80), [MealPlanBuilder.Scale](../FitGy/Services/NutritionService/MealPlanBuilder.cs#L243), [MealSnapshotService.Nutrition](../FitGy/Services/NutritionService/MealSnapshotService.cs#L72), [MealSnapshotService.Sum](../FitGy/Services/NutritionService/MealSnapshotService.cs#L77), [MealPlanResponseService.GetBalanceWarnings](../FitGy/Services/NutritionService/MealPlanResponseService.cs#L140), [MealPlanResponseService.IsOutside](../FitGy/Services/NutritionService/MealPlanResponseService.cs#L173).
- **Таблицы и поля.** `MealPlans` (`MealPlan` · `Id`, `Goal`, `DailyCalories`, `Proteins`, `Fats`, `Carbohydrates`, `StartDate`, `EndDate`, `Status`), `Meals` (`Meal` · `Id`, `MealType`, `Time`, `Date`, `ConsumptionStatus`, `MarkedTime`, `MealPlanId`), `MealItems` (`MealItem` · `Id`, `Quantity`, `PlannedRecipeName`, `PlannedCookingMethod`, `GramsPerPortion`, `CaloriesPerPortion`, `ProteinsPerPortion`, `FatsPerPortion`, `CarbohydratesPerPortion`, `MealId`, `ProductFoodId`), `Recepts` (`Recept` · `Id`, `Name`, `CookingMethod`, `Servings`, `Calories`, `Proteins`, `Fats`, `Carbohydrates`), `MealItemIngredients` (`MealItemIngredient` · `Id`, `MealItemId`, `Position`, `ProductId`, `Name`, `GramsPerPortion`, `CaloriesPer100Grams`, `ProteinsPer100Grams`, `FatsPer100Grams`, `CarbohydratesPer100Grams`), `ProductFoods` (`ProductFood` · `Id`, `Name`, `Calories`, `Proteins`, `Fats`, `Carbohydrates`), `RecipeIngredients` (`RecipeIngredient` · `Id`, `Name`, `Quantity`, `QuantityMax`, `Unit`, `ReceptId`, `ProductFoodId`).
- **Операции LINQ, EF и сохранения.** `SingleOrDefaultAsync`, `AsNoTracking`, `ToListAsync`, `Where`, `Select`, `Any`, `FirstOrDefault`, `Contains`, `ToLookup`, `SelectMany`, `Distinct`, `ToDictionaryAsync`, `Sum`, `AddRange`, `Add`, `GroupBy`, `ThenBy`, `OrderBy`.
- **Явные ветки проверки.** `NotFound()`.
- **Результат.** `Ok(MealPlanResponseService.From(plan, meals, items))`. В коде видны статусы 200, 404.

<a id="s044"></a>

#### S044 — Чтение планов питания

**Урок 4.3** · высокая · 5 ч на весь урок. **Входные знания.** Уроки 4.1–4.2 и транзакции.

- **Вызов.** `GET /api/meal-plans` · `MealPlansController.GetMealPlans` · [исходник](../FitGy/Controllers/NutritionController/MealPlansController.cs#L22) · доступ: вход.
- **Вход.** параметров предметной области нет.
- **Последовательность.** Применяет входные фильтры и правила видимости, затем материализует ответ. Точный состав проекции и сортировки разобран в указанном уроке.
- **Связанные вызовы.** [MealAccess.VisibleTo](../FitGy/Data/MealAccess.cs#L14).
- **Таблицы и поля.** `MealPlans` (`MealPlan` · `Id`, `StartDate`).
- **Операции LINQ, EF и сохранения.** `ToListAsync`, `ThenBy`, `OrderBy`, `AsNoTracking`.
- **Результат.** `Ok(mealPlans)`. В коде видны статусы 200.

<a id="s045"></a>

#### S045 — Чтение плана питания

**Урок 4.3** · высокая · 5 ч на весь урок. **Входные знания.** Уроки 4.1–4.2 и транзакции.

- **Вызов.** `GET /api/meal-plans/{id:int}` · `MealPlansController.GetMealPlanById` · [исходник](../FitGy/Controllers/NutritionController/MealPlansController.cs#L35) · доступ: вход.
- **Вход.** `int id`.
- **Последовательность.** Сужает выборку до указанного ID, проверяет отсутствие записи и возвращает её проекцию.
- **Связанные вызовы.** [MealAccess.VisibleTo](../FitGy/Data/MealAccess.cs#L14).
- **Таблицы и поля.** `MealPlans` (`MealPlan` · `Id`).
- **Операции LINQ, EF и сохранения.** `FirstOrDefaultAsync`, `AsNoTracking`.
- **Явные ветки проверки.** `NotFound("План питания не найден")`.
- **Результат.** `Ok(mealPlan)`. В коде видны статусы 200, 404.

<a id="s046"></a>

#### S046 — Удаление плана питания

**Урок 4.3** · высокая · 5 ч на весь урок. **Входные знания.** Уроки 4.1–4.2 и транзакции.

- **Вызов.** `DELETE /api/meal-plans/{id:int}` · `MealPlansController.DeleteMealPlan` · [исходник](../FitGy/Controllers/NutritionController/MealPlansController.cs#L52) · доступ: Admin.
- **Вход.** `int id`.
- **Последовательность.** Проверяет существование и допустимость удаления с учётом владельца, состояния и связей, затем удаляет запись.
- **Связанные вызовы.** [MealAccess.VisibleTo](../FitGy/Data/MealAccess.cs#L14).
- **Таблицы и поля.** `MealPlans` (`MealPlan` · `Id`), `Meals` (`Meal` · `Id`, `MealPlanId`).
- **Операции LINQ, EF и сохранения.** `FirstOrDefaultAsync`, `AnyAsync`, `Remove`, `SaveChangesAsync`.
- **Явные ветки проверки.** `NotFound("План питания не найден")`, `Conflict("Нельзя удалить план питания, содержащий приёмы пищи")`.
- **Результат.** `NoContent()`. В коде видны статусы 204, 404, 409.

<a id="s047"></a>

#### S047 — Чтение позиций приёмов пищи

**Урок 4.4** · высокая · 5 ч на весь урок. **Входные знания.** Урок 4.3, транзакции и статусы.

- **Вызов.** `GET /api/meal-items` · `MealItemsController.GetMealItems` · [исходник](../FitGy/Controllers/NutritionController/MealItemsController.cs#L24) · доступ: вход.
- **Вход.** параметров предметной области нет.
- **Последовательность.** Применяет входные фильтры и правила видимости, затем материализует ответ. Точный состав проекции и сортировки разобран в указанном уроке.
- **Связанные вызовы.** [MealAccess.VisibleTo](../FitGy/Data/MealAccess.cs#L14).
- **Таблицы и поля.** `MealItems` (`MealItem` · `Id`, `MealId`), `Meals` (`Meal` · `Id`), `MealPlans` (`MealPlan` · `Id`).
- **Операции LINQ, EF и сохранения.** `ToListAsync`, `ThenBy`, `OrderBy`, `AsNoTracking`.
- **Результат.** `Ok(mealItems)`. В коде видны статусы 200.

<a id="s048"></a>

#### S048 — Чтение позиции приёма пищи

**Урок 4.4** · высокая · 5 ч на весь урок. **Входные знания.** Урок 4.3, транзакции и статусы.

- **Вызов.** `GET /api/meal-items/{id:int}` · `MealItemsController.GetMealItemById` · [исходник](../FitGy/Controllers/NutritionController/MealItemsController.cs#L37) · доступ: вход.
- **Вход.** `int id`.
- **Последовательность.** Сужает выборку до указанного ID, проверяет отсутствие записи и возвращает её проекцию.
- **Связанные вызовы.** [MealAccess.VisibleTo](../FitGy/Data/MealAccess.cs#L14).
- **Таблицы и поля.** `MealItems` (`MealItem` · `Id`), `Meals` (`Meal` · `Id`), `MealPlans` (`MealPlan` · `Id`).
- **Операции LINQ, EF и сохранения.** `FirstOrDefaultAsync`, `AsNoTracking`.
- **Явные ветки проверки.** `NotFound("Продукт приёма пищи не найден")`.
- **Результат.** `Ok(mealItem)`. В коде видны статусы 200, 404.

<a id="s049"></a>

#### S049 — Создание позиции приёма пищи

**Урок 4.4** · высокая · 5 ч на весь урок. **Входные знания.** Урок 4.3, транзакции и статусы.

- **Вызов.** `POST /api/meal-items` · `MealItemsController.CreateMealItem` · [исходник](../FitGy/Controllers/NutritionController/MealItemsController.cs#L54) · доступ: Admin.
- **Вход.** `CreateMealItemRequest request`.
- **Именованные контракты.** [CreateMealItemRequest](../FitGy/DTOs/Nutrition/MealItemsDtos.cs#L3).
- **Последовательность.** Проверяет входные данные и ссылки, создаёт запись с прикладными ограничениями и сохраняет её в EF Core.
- **Связанные вызовы.** [MealAccess.LockMealAsync](../FitGy/Data/MealAccess.cs#L11), [MealAccess.VisibleTo](../FitGy/Data/MealAccess.cs#L14).
- **Методы контроллера.** `MealStatusAsync`.
- **Таблицы и поля.** `ProductFoods` (`ProductFood` · `Id`), `Recepts` (`Recept` · `Id`), `MealItems` (`MealItem` · `Id`, `Quantity`, `MealId`, `ProductFoodId`, `ReceptId`), `Meals` (`Meal` · `Id`, `ConsumptionStatus`), `MealPlans` (`MealPlan` · `Id`).
- **Операции LINQ, EF и сохранения.** `BeginTransactionAsync`, `AnyAsync`, `Add`, `SaveChangesAsync`, `CommitAsync`, `SingleOrDefaultAsync`, `Select`, `Where`.
- **Явные ветки проверки.** `BadRequest("Количество продукта должно быть больше нуля")`, `BadRequest("Указанный приём пищи не существует")`, `Conflict(MealAccess.MarkedMealMessage)`, `BadRequest("Укажите либо продукт, либо рецепт")`, `BadRequest("Продукт питания не найден")`, `BadRequest("Рецепт не найден")`.
- **Результат.** HTTP 201 с результатом из действия контроллера. В коде видны статусы 201, 400, 409.

<a id="s050"></a>

#### S050 — Изменение позиции приёма пищи

**Урок 4.4** · высокая · 5 ч на весь урок. **Входные знания.** Урок 4.3, транзакции и статусы.

- **Вызов.** `PUT /api/meal-items/{id:int}` · `MealItemsController.UpdateMealItem` · [исходник](../FitGy/Controllers/NutritionController/MealItemsController.cs#L109) · доступ: Admin.
- **Вход.** `int id`, `CreateMealItemRequest request`.
- **Именованные контракты.** [CreateMealItemRequest](../FitGy/DTOs/Nutrition/MealItemsDtos.cs#L3).
- **Последовательность.** Загружает целевую запись, проверяет вход и связанные данные, применяет изменения и сохраняет.
- **Связанные вызовы.** [MealAccess.VisibleTo](../FitGy/Data/MealAccess.cs#L14), [MealAccess.LockMealAsync](../FitGy/Data/MealAccess.cs#L11).
- **Методы контроллера.** `MealStatusAsync`.
- **Таблицы и поля.** `MealItems` (`MealItem` · `Id`, `Quantity`, `PlannedRecipeName`, `PlannedCookingMethod`, `GramsPerPortion`, `CaloriesPerPortion`, `ProteinsPerPortion`, `FatsPerPortion`, `CarbohydratesPerPortion`, `MealId`, `ProductFoodId`), `Meals` (`Meal` · `Id`, `ConsumptionStatus`), `MealPlans` (`MealPlan` · `Id`), `ProductFoods` (`ProductFood` · `Id`), `Recepts` (`Recept` · `Id`), `MealItemIngredients` (`MealItemIngredient` · `Id`, `MealItemId`, `GramsPerPortion`).
- **Операции LINQ, EF и сохранения.** `BeginTransactionAsync`, `FirstOrDefaultAsync`, `Distinct`, `ReloadAsync`, `AnyAsync`, `ExecuteDeleteAsync`, `Where`, `SaveChangesAsync`, `CommitAsync`, `SingleOrDefaultAsync`, `Select`.
- **Явные ветки проверки.** `BadRequest("Количество продукта должно быть больше нуля")`, `NotFound("Продукт приёма пищи не найден")`, `NotFound()`, `Conflict("Приём пищи изменился. Обновите данные.")`, `BadRequest("Указанный приём пищи не существует")`, `Conflict(MealAccess.MarkedMealMessage)`, `BadRequest("Укажите либо продукт, либо рецепт")`, `BadRequest("Продукт питания не найден")`.
- **Результат.** `Ok(mealItem)`. В коде видны статусы 200, 400, 404, 409.

<a id="s051"></a>

#### S051 — Удаление позиции приёма пищи

**Урок 4.4** · высокая · 5 ч на весь урок. **Входные знания.** Урок 4.3, транзакции и статусы.

- **Вызов.** `DELETE /api/meal-items/{id:int}` · `MealItemsController.DeleteMealItem` · [исходник](../FitGy/Controllers/NutritionController/MealItemsController.cs#L185) · доступ: Admin.
- **Вход.** `int id`.
- **Последовательность.** Проверяет существование и допустимость удаления с учётом владельца, состояния и связей, затем удаляет запись.
- **Связанные вызовы.** [MealAccess.VisibleTo](../FitGy/Data/MealAccess.cs#L14), [MealAccess.LockMealAsync](../FitGy/Data/MealAccess.cs#L11).
- **Методы контроллера.** `MealStatusAsync`.
- **Таблицы и поля.** `MealItems` (`MealItem` · `Id`, `MealId`), `Meals` (`Meal` · `Id`, `ConsumptionStatus`), `MealPlans` (`MealPlan` · `Id`).
- **Операции LINQ, EF и сохранения.** `BeginTransactionAsync`, `FirstOrDefaultAsync`, `ReloadAsync`, `Remove`, `SaveChangesAsync`, `CommitAsync`, `SingleOrDefaultAsync`, `Select`, `Where`.
- **Явные ветки проверки.** `NotFound("Продукт приёма пищи не найден")`, `NotFound()`, `Conflict(MealAccess.MarkedMealMessage)`.
- **Результат.** `NoContent()`. В коде видны статусы 204, 404, 409.

<a id="s052"></a>

#### S052 — Изменение числа порций блюда

**Урок 4.4** · высокая · 5 ч на весь урок. **Входные знания.** Урок 4.3, транзакции и статусы.

- **Вызов.** `PUT /api/nutrition/items/{id:int}/portions` · `NutritionController.SetPortions` · [исходник](../FitGy/Controllers/NutritionController/NutritionController.cs#L21) · доступ: вход.
- **Вход.** `int id`, `PortionRequest request`.
- **Именованные контракты.** [PortionRequest](../FitGy/DTOs/Nutrition/NutritionDtos.cs#L11), [MealItemSnapshot](../FitGy/Services/NutritionService/MealSnapshotService.cs#L7), [RecipeIngredientDetails](../FitGy/Services/NutritionService/RecipeNutritionService.cs#L7), [RecipeNutritionResult](../FitGy/Services/NutritionService/RecipeNutritionService.cs#L160).
- **Последовательность.** Только рецепт: загружает исторические данные для редактирования, затем меняет количество порций.
- **Связанные вызовы.** [MealAccess.VisibleTo](../FitGy/Data/MealAccess.cs#L14), [MealAccess.LockMealAsync](../FitGy/Data/MealAccess.cs#L11), [MealSnapshotHydrator.HydrateForEditAsync](../FitGy/Services/NutritionService/MealSnapshotHydrator.cs#L33), [MealSnapshotHydrator.HydrateItemsAsync](../FitGy/Services/NutritionService/MealSnapshotHydrator.cs#L45), [RecipeNutritionService.LoadIngredientsAsync](../FitGy/Services/NutritionService/RecipeNutritionService.cs#L41), [RecipeNutritionService.CalculateAsync](../FitGy/Services/NutritionService/RecipeNutritionService.cs#L52), [IngredientWeightService.GetAverageWeightInGramsAsync](../FitGy/Services/NutritionService/IngredientWeightService.cs#L17), [MealSnapshotService.Apply](../FitGy/Services/NutritionService/MealSnapshotService.cs#L11), [MealSnapshotService.CreateSnapshot](../FitGy/Services/NutritionService/MealSnapshotService.cs#L41).
- **Методы контроллера.** `EditItem`, `EditMeal`.
- **Таблицы и поля.** `MealItems` (`MealItem` · `Id`, `Quantity`, `PlannedRecipeName`, `PlannedCookingMethod`, `GramsPerPortion`, `CaloriesPerPortion`, `ProteinsPerPortion`, `FatsPerPortion`, `CarbohydratesPerPortion`, `MealId`, `ProductFoodId`), `Meals` (`Meal` · `Id`, `ConsumptionStatus`), `MealPlans` (`MealPlan` · `Id`, `Proteins`, `Fats`, `Carbohydrates`, `Status`), `MealItemIngredients` (`MealItemIngredient` · `Id`, `MealItemId`, `ProductId`, `Name`, `GramsPerPortion`, `CaloriesPer100Grams`, `ProteinsPer100Grams`, `FatsPer100Grams`, `CarbohydratesPer100Grams`), `ProductFoods` (`ProductFood` · `Id`, `Name`, `Calories`, `Proteins`, `Fats`, `Carbohydrates`), `Recepts` (`Recept` · `Id`, `Name`, `CookingMethod`, `Servings`, `Calories`, `Proteins`, `Fats`, `Carbohydrates`), `RecipeIngredients` (`RecipeIngredient` · `Id`, `Name`, `Quantity`, `QuantityMax`, `Unit`, `ReceptId`, `ProductFoodId`).
- **Операции LINQ, EF и сохранения.** `SingleOrDefaultAsync`, `Select`, `Where`, `AsNoTracking`, `BeginTransactionAsync`, `SaveChangesAsync`, `CommitAsync`, `ToListAsync`, `AddRange`, `SelectMany`, `Distinct`, `ToDictionaryAsync`, `Contains`, `ToLookup`, `Sum`, `Add`.
- **Явные ветки проверки.** `Conflict("Для продукта укажите количество граммов.")`, `NotFound()`, `Conflict(MealAccess.MarkedMealMessage)`.
- **Результат.** `Ok()`. В коде видны статусы 200, 404, 409.

<a id="s053"></a>

#### S053 — Изменение граммов продукта

**Урок 4.4** · высокая · 5 ч на весь урок. **Входные знания.** Урок 4.3, транзакции и статусы.

- **Вызов.** `PUT /api/nutrition/items/{id:int}/grams` · `NutritionController.SetWeight` · [исходник](../FitGy/Controllers/NutritionController/NutritionController.cs#L32) · доступ: вход.
- **Вход.** `int id`, `WeightRequest request`.
- **Именованные контракты.** [WeightRequest](../FitGy/DTOs/Nutrition/NutritionDtos.cs#L5), [MealItemSnapshot](../FitGy/Services/NutritionService/MealSnapshotService.cs#L7), [RecipeIngredientDetails](../FitGy/Services/NutritionService/RecipeNutritionService.cs#L7), [RecipeNutritionResult](../FitGy/Services/NutritionService/RecipeNutritionService.cs#L160).
- **Последовательность.** Только прямой продукт: загружает исторические данные для редактирования, затем меняет количество в граммах.
- **Связанные вызовы.** [MealAccess.VisibleTo](../FitGy/Data/MealAccess.cs#L14), [MealAccess.LockMealAsync](../FitGy/Data/MealAccess.cs#L11), [MealSnapshotHydrator.HydrateForEditAsync](../FitGy/Services/NutritionService/MealSnapshotHydrator.cs#L33), [MealSnapshotHydrator.HydrateItemsAsync](../FitGy/Services/NutritionService/MealSnapshotHydrator.cs#L45), [RecipeNutritionService.LoadIngredientsAsync](../FitGy/Services/NutritionService/RecipeNutritionService.cs#L41), [RecipeNutritionService.CalculateAsync](../FitGy/Services/NutritionService/RecipeNutritionService.cs#L52), [IngredientWeightService.GetAverageWeightInGramsAsync](../FitGy/Services/NutritionService/IngredientWeightService.cs#L17), [MealSnapshotService.Apply](../FitGy/Services/NutritionService/MealSnapshotService.cs#L11), [MealSnapshotService.CreateSnapshot](../FitGy/Services/NutritionService/MealSnapshotService.cs#L41).
- **Методы контроллера.** `EditItem`, `EditMeal`.
- **Таблицы и поля.** `MealItems` (`MealItem` · `Id`, `Quantity`, `PlannedRecipeName`, `PlannedCookingMethod`, `GramsPerPortion`, `CaloriesPerPortion`, `ProteinsPerPortion`, `FatsPerPortion`, `CarbohydratesPerPortion`, `MealId`, `ProductFoodId`), `Meals` (`Meal` · `Id`, `ConsumptionStatus`), `MealPlans` (`MealPlan` · `Id`, `Proteins`, `Fats`, `Carbohydrates`, `Status`), `MealItemIngredients` (`MealItemIngredient` · `Id`, `MealItemId`, `ProductId`, `Name`, `GramsPerPortion`, `CaloriesPer100Grams`, `ProteinsPer100Grams`, `FatsPer100Grams`, `CarbohydratesPer100Grams`), `ProductFoods` (`ProductFood` · `Id`, `Name`, `Calories`, `Proteins`, `Fats`, `Carbohydrates`), `Recepts` (`Recept` · `Id`, `Name`, `CookingMethod`, `Servings`, `Calories`, `Proteins`, `Fats`, `Carbohydrates`), `RecipeIngredients` (`RecipeIngredient` · `Id`, `Name`, `Quantity`, `QuantityMax`, `Unit`, `ReceptId`, `ProductFoodId`).
- **Операции LINQ, EF и сохранения.** `SingleOrDefaultAsync`, `Select`, `Where`, `AsNoTracking`, `BeginTransactionAsync`, `SaveChangesAsync`, `CommitAsync`, `ToListAsync`, `AddRange`, `SelectMany`, `Distinct`, `ToDictionaryAsync`, `Contains`, `ToLookup`, `Sum`, `Add`.
- **Явные ветки проверки.** `Conflict("Для рецепта укажите количество порций.")`, `NotFound()`, `Conflict(MealAccess.MarkedMealMessage)`.
- **Результат.** `Ok()`. В коде видны статусы 200, 404, 409.

<a id="s054"></a>

#### S054 — Правка ингредиентов блюда

**Урок 4.4** · высокая · 5 ч на весь урок. **Входные знания.** Урок 4.3, транзакции и статусы.

- **Вызов.** `PUT /api/nutrition/items/{id:int}/ingredients` · `NutritionController.SetIngredients` · [исходник](../FitGy/Controllers/NutritionController/NutritionController.cs#L44) · доступ: вход.
- **Вход.** `int id`, `IngredientsRequest request`.
- **Именованные контракты.** [IngredientsRequest](../FitGy/DTOs/Nutrition/NutritionDtos.cs#L33), [PlanningRecipe](../FitGy/Services/NutritionService/RecipePlanningService.cs#L9), [RecipeIngredientDetails](../FitGy/Services/NutritionService/RecipeNutritionService.cs#L7), [RecipeNutritionResult](../FitGy/Services/NutritionService/RecipeNutritionService.cs#L160), [NutritionValues](../FitGy/Services/NutritionService/RecipeNutritionService.cs#L149), [MealItemSnapshot](../FitGy/Services/NutritionService/MealSnapshotService.cs#L7).
- **Последовательность.** По разрешённым продуктам проверяет состав, сворачивает веса по ID и пересчитывает снимок.
- **Связанные вызовы.** [MealAccess.VisibleTo](../FitGy/Data/MealAccess.cs#L14), [MealAccess.LockMealAsync](../FitGy/Data/MealAccess.cs#L11), [RecipePlanningService.GetCandidatesAsync](../FitGy/Services/NutritionService/RecipePlanningService.cs#L38), [RecipeNutritionService.LoadIngredientsAsync](../FitGy/Services/NutritionService/RecipeNutritionService.cs#L41), [RecipeNutritionService.CalculateAsync](../FitGy/Services/NutritionService/RecipeNutritionService.cs#L52), [IngredientWeightService.GetAverageWeightInGramsAsync](../FitGy/Services/NutritionService/IngredientWeightService.cs#L17), [IngredientWeightService.NormalizeUnit](../FitGy/Services/NutritionService/IngredientWeightService.cs#L66), [RecipePlanningService.Prepare](../FitGy/Services/NutritionService/RecipePlanningService.cs#L89), [DishClassification.Kind](../FitGy/Services/NutritionService/DishClassification.cs#L7), [DishClassification.MealTypes](../FitGy/Services/NutritionService/DishClassification.cs#L28), [RecipePlanningService.Allows](../FitGy/Services/NutritionService/RecipePlanningService.cs#L26), [MealPlanBuilder.Scale](../FitGy/Services/NutritionService/MealPlanBuilder.cs#L243), [DishClassification.Role](../FitGy/Services/NutritionService/DishClassification.cs#L38), [RecipePlanningService.LoadTeaAsync](../FitGy/Services/NutritionService/RecipePlanningService.cs#L73), [MealSnapshotService.Sum](../FitGy/Services/NutritionService/MealSnapshotService.cs#L77), [MealSnapshotService.ReplaceIngredientsAsync](../FitGy/Services/NutritionService/MealSnapshotService.cs#L65), [MealSnapshotService.AddIngredients](../FitGy/Services/NutritionService/MealSnapshotService.cs#L58), [MealSnapshotService.CreateSnapshot](../FitGy/Services/NutritionService/MealSnapshotService.cs#L41).
- **Методы контроллера.** `EditItem`, `EditMeal`, `Settings`.
- **Таблицы и поля.** `ProductFoods` (`ProductFood` · `Id`, `Name`, `Calories`, `Proteins`, `Fats`, `Carbohydrates`), `Recepts` (`Recept` · `Id`, `SourceCategory`, `Name`, `CookingMethod`, `Servings`, `Calories`, `Proteins`, `Fats`, `Carbohydrates`), `MealItems` (`MealItem` · `Id`, `Quantity`, `PlannedRecipeName`, `PlannedCookingMethod`, `GramsPerPortion`, `CaloriesPerPortion`, `ProteinsPerPortion`, `FatsPerPortion`, `CarbohydratesPerPortion`, `MealId`, `ProductFoodId`), `Meals` (`Meal` · `Id`, `ConsumptionStatus`), `MealPlans` (`MealPlan` · `Id`, `Proteins`, `Fats`, `Carbohydrates`, `Status`, `UserId`), `NutritionSettings` (`NutritionSettings` · `UserId`, `ExcludedProductIds`, `Proteins`, `Fats`, `Carbohydrates`), `RecipeIngredients` (`RecipeIngredient` · `Id`, `Name`, `Quantity`, `QuantityMax`, `Unit`, `ReceptId`, `ProductFoodId`), `ProductUnitConversions` (`ProductUnitConversion` · `Id`, `ProductFoodId`, `Unit`, `GramsPerUnit`), `MealItemIngredients` (`MealItemIngredient` · `Id`, `MealItemId`, `Position`, `ProductId`, `Name`, `GramsPerPortion`, `CaloriesPer100Grams`, `ProteinsPer100Grams`, `FatsPer100Grams`, `CarbohydratesPer100Grams`).
- **Операции LINQ, EF и сохранения.** `ToHashSet`, `Select`, `SelectMany`, `Distinct`, `Any`, `Contains`, `ToDictionaryAsync`, `Where`, `AsNoTracking`, `GroupBy`, `Sum`, `SingleAsync`, `SingleOrDefaultAsync`, `BeginTransactionAsync`, `SaveChangesAsync`, `CommitAsync`, `ToListAsync`, `OrderBy`, `Add`, `ToLookup`, `ExecuteDeleteAsync`, `AddRange`.
- **Явные ветки проверки.** `Conflict("Редактирование состава доступно для блюда.")`, `Conflict("Сначала сохраните настройки питания.")`, `Conflict("Некоторые продукты не прошли проверку для ваших текущих ограничений.")`, `BadRequest("Некоторые продукты не найдены.")`, `NotFound()`, `Conflict(MealAccess.MarkedMealMessage)`.
- **Результат.** `Ok()`. В коде видны статусы 200, 400, 404, 409.

<a id="s055"></a>

#### S055 — Явная или автоматическая замена блюда

**Урок 4.4** · высокая · 5 ч на весь урок. **Входные знания.** Урок 4.3, транзакции и статусы.

- **Вызов.** `POST /api/nutrition/items/{id:int}/replace` · `NutritionController.Replace` · [исходник](../FitGy/Controllers/NutritionController/NutritionController.cs#L87) · доступ: вход.
- **Вход.** `int id`, `RecipeRequest request`.
- **Именованные контракты.** [RecipeRequest](../FitGy/DTOs/Nutrition/NutritionDtos.cs#L17), [PlanningRecipe](../FitGy/Services/NutritionService/RecipePlanningService.cs#L9), [NutritionValues](../FitGy/Services/NutritionService/RecipeNutritionService.cs#L149), [RecipeComposition](../FitGy/Services/NutritionService/RecipeNutritionService.cs#L9), [RecipeIngredientDetails](../FitGy/Services/NutritionService/RecipeNutritionService.cs#L7), [RecipeNutritionResult](../FitGy/Services/NutritionService/RecipeNutritionService.cs#L160), [MealItemSnapshot](../FitGy/Services/NutritionService/MealSnapshotService.cs#L7).
- **Последовательность.** Выбирает совместимый рецепт явно или по близости КБЖУ, применяет новый снимок под блокировкой.
- **Связанные вызовы.** [MealAccess.VisibleTo](../FitGy/Data/MealAccess.cs#L14), [MealAccess.LockMealAsync](../FitGy/Data/MealAccess.cs#L11), [RecipePlanningService.GetCandidateAsync](../FitGy/Services/NutritionService/RecipePlanningService.cs#L58), [RecipePlanningService.LoadTeaAsync](../FitGy/Services/NutritionService/RecipePlanningService.cs#L73), [MealPlanBuilder.Scale](../FitGy/Services/NutritionService/MealPlanBuilder.cs#L243), [RecipeNutritionService.LoadAsync](../FitGy/Services/NutritionService/RecipeNutritionService.cs#L32), [RecipeNutritionService.LoadIngredientsAsync](../FitGy/Services/NutritionService/RecipeNutritionService.cs#L41), [RecipePlanningService.Allows](../FitGy/Services/NutritionService/RecipePlanningService.cs#L26), [RecipePlanningService.Prepare](../FitGy/Services/NutritionService/RecipePlanningService.cs#L89), [DishClassification.Kind](../FitGy/Services/NutritionService/DishClassification.cs#L7), [DishClassification.MealTypes](../FitGy/Services/NutritionService/DishClassification.cs#L28), [DishClassification.Role](../FitGy/Services/NutritionService/DishClassification.cs#L38), [RecipeNutritionService.CalculateAsync](../FitGy/Services/NutritionService/RecipeNutritionService.cs#L52), [IngredientWeightService.GetAverageWeightInGramsAsync](../FitGy/Services/NutritionService/IngredientWeightService.cs#L17), [IngredientWeightService.NormalizeUnit](../FitGy/Services/NutritionService/IngredientWeightService.cs#L66), [RecipePlanningService.GetCandidatesAsync](../FitGy/Services/NutritionService/RecipePlanningService.cs#L38), [MealSnapshotHydrator.HydrateForEditAsync](../FitGy/Services/NutritionService/MealSnapshotHydrator.cs#L33), [MealSnapshotHydrator.HydrateItemsAsync](../FitGy/Services/NutritionService/MealSnapshotHydrator.cs#L45), [MealSnapshotService.Apply](../FitGy/Services/NutritionService/MealSnapshotService.cs#L11), [MealSnapshotService.CreateSnapshot](../FitGy/Services/NutritionService/MealSnapshotService.cs#L41), [MealSnapshotService.Nutrition](../FitGy/Services/NutritionService/MealSnapshotService.cs#L72), [MealPlanBuilder.Distance](../FitGy/Services/NutritionService/MealPlanBuilder.cs#L238), [MealPlanBuilder.Delta](../FitGy/Services/NutritionService/MealPlanBuilder.cs#L242), [MealSnapshotService.ReplaceIngredientsAsync](../FitGy/Services/NutritionService/MealSnapshotService.cs#L65), [MealSnapshotService.AddIngredients](../FitGy/Services/NutritionService/MealSnapshotService.cs#L58).
- **Методы контроллера.** `EditItem`, `EditMeal`, `Settings`.
- **Таблицы и поля.** `MealItems` (`MealItem` · `Id`, `Quantity`, `PlannedRecipeName`, `PlannedCookingMethod`, `GramsPerPortion`, `CaloriesPerPortion`, `ProteinsPerPortion`, `FatsPerPortion`, `CarbohydratesPerPortion`, `MealId`, `ProductFoodId`), `Meals` (`Meal` · `Id`, `MealType`, `ConsumptionStatus`), `MealPlans` (`MealPlan` · `Id`, `DailyCalories`, `Proteins`, `Fats`, `Carbohydrates`, `Status`, `UserId`), `NutritionSettings` (`NutritionSettings` · `UserId`, `ExcludedProductIds`, `DailyCalories`, `Proteins`, `Fats`, `Carbohydrates`), `ProductFoods` (`ProductFood` · `Id`, `Name`, `Calories`, `Proteins`, `Fats`, `Carbohydrates`), `Recepts` (`Recept` · `Id`, `SourceCategory`, `Name`, `CookingMethod`, `Servings`, `Calories`, `Proteins`, `Fats`, `Carbohydrates`), `RecipeIngredients` (`RecipeIngredient` · `Id`, `Name`, `Quantity`, `QuantityMax`, `Unit`, `ReceptId`, `ProductFoodId`), `ProductUnitConversions` (`ProductUnitConversion` · `Id`, `ProductFoodId`, `Unit`, `GramsPerUnit`), `MealItemIngredients` (`MealItemIngredient` · `Id`, `MealItemId`, `ProductId`, `Name`, `GramsPerPortion`, `CaloriesPer100Grams`, `ProteinsPer100Grams`, `FatsPer100Grams`, `CarbohydratesPer100Grams`).
- **Операции LINQ, EF и сохранения.** `Contains`, `Where`, `FirstOrDefault`, `ThenBy`, `OrderBy`, `SelectMany`, `Select`, `SingleOrDefaultAsync`, `AsNoTracking`, `BeginTransactionAsync`, `SaveChangesAsync`, `CommitAsync`, `ToListAsync`, `ToLookup`, `ToHashSet`, `Any`, `Sum`, `Add`, `AddRange`, `Distinct`, `ToDictionaryAsync`, `Max`, `ExecuteDeleteAsync`.
- **Явные ветки проверки.** `Conflict("Сначала сохраните настройки питания.")`, `Conflict("Нет подходящей замены для этого приёма пищи.")`, `NotFound()`, `Conflict(MealAccess.MarkedMealMessage)`.
- **Результат.** `Ok()`. В коде видны статусы 200, 404, 409.

<a id="s056"></a>

#### S056 — Добавление рецепта или напитка к приёму

**Урок 4.4** · высокая · 5 ч на весь урок. **Входные знания.** Урок 4.3, транзакции и статусы.

- **Вызов.** `POST /api/nutrition/meals/{mealId:int}/items` · `NutritionController.Add` · [исходник](../FitGy/Controllers/NutritionController/NutritionController.cs#L138) · доступ: вход.
- **Вход.** `int mealId`, `RecipeRequest request`.
- **Именованные контракты.** [RecipeRequest](../FitGy/DTOs/Nutrition/NutritionDtos.cs#L17), [PlanningRecipe](../FitGy/Services/NutritionService/RecipePlanningService.cs#L9), [NutritionValues](../FitGy/Services/NutritionService/RecipeNutritionService.cs#L149), [RecipeComposition](../FitGy/Services/NutritionService/RecipeNutritionService.cs#L9), [RecipeIngredientDetails](../FitGy/Services/NutritionService/RecipeNutritionService.cs#L7), [RecipeNutritionResult](../FitGy/Services/NutritionService/RecipeNutritionService.cs#L160), [MealItemSnapshot](../FitGy/Services/NutritionService/MealSnapshotService.cs#L7).
- **Последовательность.** Проверяет условия вызова, выполняет операции из списка ниже и формирует ответ. Правила перехода и граничные случаи разобраны в уроке.
- **Связанные вызовы.** [MealAccess.LockMealAsync](../FitGy/Data/MealAccess.cs#L11), [MealAccess.VisibleTo](../FitGy/Data/MealAccess.cs#L14), [RecipePlanningService.GetCandidateAsync](../FitGy/Services/NutritionService/RecipePlanningService.cs#L58), [RecipePlanningService.LoadTeaAsync](../FitGy/Services/NutritionService/RecipePlanningService.cs#L73), [MealPlanBuilder.Scale](../FitGy/Services/NutritionService/MealPlanBuilder.cs#L243), [RecipeNutritionService.LoadAsync](../FitGy/Services/NutritionService/RecipeNutritionService.cs#L32), [RecipeNutritionService.LoadIngredientsAsync](../FitGy/Services/NutritionService/RecipeNutritionService.cs#L41), [RecipePlanningService.Allows](../FitGy/Services/NutritionService/RecipePlanningService.cs#L26), [RecipePlanningService.Prepare](../FitGy/Services/NutritionService/RecipePlanningService.cs#L89), [DishClassification.Kind](../FitGy/Services/NutritionService/DishClassification.cs#L7), [DishClassification.MealTypes](../FitGy/Services/NutritionService/DishClassification.cs#L28), [DishClassification.Role](../FitGy/Services/NutritionService/DishClassification.cs#L38), [RecipeNutritionService.CalculateAsync](../FitGy/Services/NutritionService/RecipeNutritionService.cs#L52), [IngredientWeightService.GetAverageWeightInGramsAsync](../FitGy/Services/NutritionService/IngredientWeightService.cs#L17), [IngredientWeightService.NormalizeUnit](../FitGy/Services/NutritionService/IngredientWeightService.cs#L66), [MealSnapshotService.Apply](../FitGy/Services/NutritionService/MealSnapshotService.cs#L11), [MealSnapshotService.CreateSnapshot](../FitGy/Services/NutritionService/MealSnapshotService.cs#L41), [MealSnapshotService.AddIngredients](../FitGy/Services/NutritionService/MealSnapshotService.cs#L58).
- **Методы контроллера.** `EditMeal`, `Settings`.
- **Таблицы и поля.** `MealItems` (`MealItem` · `Id`, `Quantity`, `PlannedRecipeName`, `PlannedCookingMethod`, `GramsPerPortion`, `CaloriesPerPortion`, `ProteinsPerPortion`, `FatsPerPortion`, `CarbohydratesPerPortion`, `MealId`, `ProductFoodId`), `Meals` (`Meal` · `Id`, `MealType`, `ConsumptionStatus`), `MealPlans` (`MealPlan` · `Id`, `Proteins`, `Fats`, `Carbohydrates`, `Status`, `UserId`), `NutritionSettings` (`NutritionSettings` · `UserId`, `ExcludedProductIds`, `Proteins`, `Fats`, `Carbohydrates`), `ProductFoods` (`ProductFood` · `Id`, `Name`, `Calories`, `Proteins`, `Fats`, `Carbohydrates`), `Recepts` (`Recept` · `Id`, `SourceCategory`, `Name`, `CookingMethod`, `Servings`, `Calories`, `Proteins`, `Fats`, `Carbohydrates`), `RecipeIngredients` (`RecipeIngredient` · `Id`, `Name`, `Quantity`, `QuantityMax`, `Unit`, `ReceptId`, `ProductFoodId`), `ProductUnitConversions` (`ProductUnitConversion` · `Id`, `ProductFoodId`, `Unit`, `GramsPerUnit`), `MealItemIngredients` (`MealItemIngredient` · `Id`, `MealItemId`, `Position`, `ProductId`, `Name`, `GramsPerPortion`, `CaloriesPer100Grams`, `ProteinsPer100Grams`, `FatsPer100Grams`, `CarbohydratesPer100Grams`).
- **Операции LINQ, EF и сохранения.** `Contains`, `Add`, `SaveChangesAsync`, `BeginTransactionAsync`, `SingleOrDefaultAsync`, `CommitAsync`, `AsNoTracking`, `ToListAsync`, `ToLookup`, `ToHashSet`, `Any`, `Sum`, `Select`, `AddRange`.
- **Явные ветки проверки.** `Conflict("Сначала сохраните настройки питания.")`, `Conflict("Рецепт не подходит для этого приёма пищи или ваших ограничений.")`, `NotFound()`, `Conflict(MealAccess.MarkedMealMessage)`.
- **Результат.** `Ok()`. В коде видны статусы 200, 404, 409.

<a id="s057"></a>

#### S057 — Удаление позиции из приёма

**Урок 4.4** · высокая · 5 ч на весь урок. **Входные знания.** Урок 4.3, транзакции и статусы.

- **Вызов.** `DELETE /api/nutrition/items/{id:int}` · `NutritionController.Delete` · [исходник](../FitGy/Controllers/NutritionController/NutritionController.cs#L160) · доступ: вход.
- **Вход.** `int id`.
- **Последовательность.** Удаляет видимую позицию из незакрытого приёма в транзакции.
- **Связанные вызовы.** [MealAccess.VisibleTo](../FitGy/Data/MealAccess.cs#L14), [MealAccess.LockMealAsync](../FitGy/Data/MealAccess.cs#L11).
- **Методы контроллера.** `EditItem`, `EditMeal`.
- **Таблицы и поля.** `MealItems` (`MealItem` · `Id`, `MealId`), `Meals` (`Meal` · `Id`, `ConsumptionStatus`), `MealPlans` (`MealPlan` · `Id`).
- **Операции LINQ, EF и сохранения.** `Remove`, `SingleOrDefaultAsync`, `Select`, `Where`, `AsNoTracking`, `BeginTransactionAsync`, `SaveChangesAsync`, `CommitAsync`.
- **Явные ветки проверки.** `NotFound()`, `Conflict(MealAccess.MarkedMealMessage)`.
- **Результат.** `Task.FromResult<IActionResult>(NoContent())`. В коде видны статусы 204, 404, 409.

<a id="s058"></a>

#### S058 — Изменение отметки приёма

**Урок 4.4** · высокая · 5 ч на весь урок. **Входные знания.** Урок 4.3, транзакции и статусы.

- **Вызов.** `PUT /api/nutrition/meals/{mealId:int}/status` · `NutritionController.SetStatus` · [исходник](../FitGy/Controllers/NutritionController/NutritionController.cs#L168) · доступ: вход.
- **Вход.** `int mealId`, `StatusRequest request`.
- **Именованные контракты.** [StatusRequest](../FitGy/DTOs/Nutrition/NutritionDtos.cs#L39).
- **Последовательность.** Ставит planned/eaten/skipped и меняет MarkedTime при смене статуса.
- **Связанные вызовы.** [MealAccess.LockMealAsync](../FitGy/Data/MealAccess.cs#L11), [MealAccess.VisibleTo](../FitGy/Data/MealAccess.cs#L14).
- **Методы контроллера.** `EditMeal`.
- **Таблицы и поля.** `Meals` (`Meal` · `Id`, `ConsumptionStatus`, `MarkedTime`), `MealPlans` (`MealPlan` · `Id`, `Status`).
- **Операции LINQ, EF и сохранения.** `BeginTransactionAsync`, `SingleOrDefaultAsync`, `SaveChangesAsync`, `CommitAsync`.
- **Явные ветки проверки.** `NotFound()`, `Conflict(MealAccess.MarkedMealMessage)`.
- **Результат.** `Task.FromResult<IActionResult>(Ok())`. В коде видны статусы 200, 400, 404, 409.

<a id="s059"></a>

#### S059 — Список покупок JSON

**Урок 4.5** · средняя · 3 ч на весь урок. **Входные знания.** Урок 4.4, группировки и nullable значения.

- **Вызов.** `GET /api/nutrition/plans/{id:int}/shopping-list` · `NutritionController.Shopping` · [исходник](../FitGy/Controllers/NutritionController/NutritionController.cs#L185) · доступ: вход.
- **Вход.** `int id`.
- **Именованные контракты.** [MealItemSnapshot](../FitGy/Services/NutritionService/MealSnapshotService.cs#L7), [ShoppingReport](../FitGy/Services/NutritionService/NutritionReportService.cs#L6).
- **Последовательность.** Применяет входные фильтры и правила видимости, затем материализует ответ. Точный состав проекции и сортировки разобран в указанном уроке.
- **Связанные вызовы.** [MealAccess.VisibleTo](../FitGy/Data/MealAccess.cs#L14), [MealSnapshotHydrator.LoadPlanItemsAsync](../FitGy/Services/NutritionService/MealSnapshotHydrator.cs#L9), [MealSnapshotHydrator.HydrateItemsAsync](../FitGy/Services/NutritionService/MealSnapshotHydrator.cs#L45), [RecipeNutritionService.LoadIngredientsAsync](../FitGy/Services/NutritionService/RecipeNutritionService.cs#L41), [RecipeNutritionService.CalculateAsync](../FitGy/Services/NutritionService/RecipeNutritionService.cs#L52), [MealSnapshotService.Apply](../FitGy/Services/NutritionService/MealSnapshotService.cs#L11), [MealSnapshotService.CreateSnapshot](../FitGy/Services/NutritionService/MealSnapshotService.cs#L41), [NutritionReportService.Shopping](../FitGy/Services/NutritionService/NutritionReportService.cs#L12).
- **Методы контроллера.** `LoadPlan`.
- **Таблицы и поля.** `MealPlans` (`MealPlan` · `Id`, `Proteins`, `Fats`, `Carbohydrates`, `Status`), `Meals` (`Meal` · `Id`, `MealPlanId`), `MealItems` (`MealItem` · `Id`, `Quantity`, `PlannedRecipeName`, `GramsPerPortion`, `CaloriesPerPortion`, `ProteinsPerPortion`, `FatsPerPortion`, `CarbohydratesPerPortion`, `MealId`, `ProductFoodId`, `ReceptId`), `Recepts` (`Recept` · `Id`, `Name`, `CookingMethod`, `Servings`, `Calories`, `Proteins`, `Fats`, `Carbohydrates`), `MealItemIngredients` (`MealItemIngredient` · `Id`, `MealItemId`, `Position`, `ProductId`, `Name`, `GramsPerPortion`, `CaloriesPer100Grams`, `ProteinsPer100Grams`, `FatsPer100Grams`, `CarbohydratesPer100Grams`), `ProductFoods` (`ProductFood` · `Id`, `Name`, `Calories`, `Proteins`, `Fats`, `Carbohydrates`).
- **Операции LINQ, EF и сохранения.** `AnyAsync`, `AsNoTracking`, `ToListAsync`, `Where`, `Select`, `Any`, `FirstOrDefault`, `Contains`, `ToLookup`, `SelectMany`, `Distinct`, `ToDictionaryAsync`, `Sum`, `AddRange`, `Add`, `OrderBy`.
- **Результат.** `loaded == null ? NotFound() : Ok(NutritionReportService.Shopping(loaded.Value.Items))`. В коде видны статусы 200, 404.

<a id="s060"></a>

#### S060 — Список покупок CSV

**Урок 4.5** · средняя · 3 ч на весь урок. **Входные знания.** Урок 4.4, группировки и nullable значения.

- **Вызов.** `GET /api/nutrition/plans/{id:int}/shopping-list.csv` · `NutritionController.DownloadShopping` · [исходник](../FitGy/Controllers/NutritionController/NutritionController.cs#L192) · доступ: вход.
- **Вход.** `int id`.
- **Именованные контракты.** [MealItemSnapshot](../FitGy/Services/NutritionService/MealSnapshotService.cs#L7), [ShoppingReport](../FitGy/Services/NutritionService/NutritionReportService.cs#L6).
- **Последовательность.** Применяет входные фильтры и правила видимости, затем материализует ответ. Точный состав проекции и сортировки разобран в указанном уроке.
- **Связанные вызовы.** [MealAccess.VisibleTo](../FitGy/Data/MealAccess.cs#L14), [MealSnapshotHydrator.LoadPlanItemsAsync](../FitGy/Services/NutritionService/MealSnapshotHydrator.cs#L9), [MealSnapshotHydrator.HydrateItemsAsync](../FitGy/Services/NutritionService/MealSnapshotHydrator.cs#L45), [RecipeNutritionService.LoadIngredientsAsync](../FitGy/Services/NutritionService/RecipeNutritionService.cs#L41), [RecipeNutritionService.CalculateAsync](../FitGy/Services/NutritionService/RecipeNutritionService.cs#L52), [MealSnapshotService.Apply](../FitGy/Services/NutritionService/MealSnapshotService.cs#L11), [MealSnapshotService.CreateSnapshot](../FitGy/Services/NutritionService/MealSnapshotService.cs#L41), [NutritionReportService.Shopping](../FitGy/Services/NutritionService/NutritionReportService.cs#L12), [NutritionReportService.Csv](../FitGy/Services/NutritionService/NutritionReportService.cs#L46).
- **Методы контроллера.** `LoadPlan`.
- **Таблицы и поля.** `MealPlans` (`MealPlan` · `Id`, `Proteins`, `Fats`, `Carbohydrates`, `Status`), `Meals` (`Meal` · `Id`, `MealPlanId`), `MealItems` (`MealItem` · `Id`, `Quantity`, `PlannedRecipeName`, `GramsPerPortion`, `CaloriesPerPortion`, `ProteinsPerPortion`, `FatsPerPortion`, `CarbohydratesPerPortion`, `MealId`, `ProductFoodId`, `ReceptId`), `Recepts` (`Recept` · `Id`, `Name`, `CookingMethod`, `Servings`, `Calories`, `Proteins`, `Fats`, `Carbohydrates`), `MealItemIngredients` (`MealItemIngredient` · `Id`, `MealItemId`, `Position`, `ProductId`, `Name`, `GramsPerPortion`, `CaloriesPer100Grams`, `ProteinsPer100Grams`, `FatsPer100Grams`, `CarbohydratesPer100Grams`), `ProductFoods` (`ProductFood` · `Id`, `Name`, `Calories`, `Proteins`, `Fats`, `Carbohydrates`).
- **Операции LINQ, EF и сохранения.** `AnyAsync`, `AsNoTracking`, `ToListAsync`, `Where`, `Select`, `Any`, `FirstOrDefault`, `Contains`, `ToLookup`, `SelectMany`, `Distinct`, `ToDictionaryAsync`, `Sum`, `AddRange`, `Add`, `OrderBy`, `Join`.
- **Явные ветки проверки.** `NotFound()`, `Conflict(new { message = "У некоторых старых блюд не определён состав.", report.UnresolvedItemIds })`.
- **Результат.** файл CSV, либо 409 при неразрешённых исторических позициях. В коде видны статусы 200, 404, 409.

<a id="s061"></a>

#### S061 — Статистика питания по одному плану

**Урок 4.5** · средняя · 3 ч на весь урок. **Входные знания.** Урок 4.4, группировки и nullable значения.

- **Вызов.** `GET /api/nutrition/plans/{id:int}/statistics` · `NutritionController.Statistics` · [исходник](../FitGy/Controllers/NutritionController/NutritionController.cs#L207) · доступ: вход.
- **Вход.** `int id`.
- **Именованные контракты.** [MealItemSnapshot](../FitGy/Services/NutritionService/MealSnapshotService.cs#L7), [ConsumptionReport](../FitGy/Services/NutritionService/NutritionReportService.cs#L7), [NutritionValues](../FitGy/Services/NutritionService/RecipeNutritionService.cs#L149).
- **Последовательность.** Применяет входные фильтры и правила видимости, затем материализует ответ. Точный состав проекции и сортировки разобран в указанном уроке.
- **Связанные вызовы.** [MealAccess.VisibleTo](../FitGy/Data/MealAccess.cs#L14), [MealSnapshotHydrator.LoadPlanItemsAsync](../FitGy/Services/NutritionService/MealSnapshotHydrator.cs#L9), [MealSnapshotHydrator.HydrateItemsAsync](../FitGy/Services/NutritionService/MealSnapshotHydrator.cs#L45), [RecipeNutritionService.LoadIngredientsAsync](../FitGy/Services/NutritionService/RecipeNutritionService.cs#L41), [RecipeNutritionService.CalculateAsync](../FitGy/Services/NutritionService/RecipeNutritionService.cs#L52), [MealSnapshotService.Apply](../FitGy/Services/NutritionService/MealSnapshotService.cs#L11), [MealSnapshotService.CreateSnapshot](../FitGy/Services/NutritionService/MealSnapshotService.cs#L41), [NutritionReportService.Statistics](../FitGy/Services/NutritionService/NutritionReportService.cs#L36), [MealSnapshotService.Sum](../FitGy/Services/NutritionService/MealSnapshotService.cs#L77).
- **Методы контроллера.** `LoadPlan`.
- **Таблицы и поля.** `MealPlans` (`MealPlan` · `Id`, `Proteins`, `Fats`, `Carbohydrates`, `Status`), `Meals` (`Meal` · `Id`, `ConsumptionStatus`, `MealPlanId`), `MealItems` (`MealItem` · `Id`, `Quantity`, `PlannedRecipeName`, `GramsPerPortion`, `CaloriesPerPortion`, `ProteinsPerPortion`, `FatsPerPortion`, `CarbohydratesPerPortion`, `MealId`, `ProductFoodId`, `ReceptId`), `Recepts` (`Recept` · `Id`, `Name`, `CookingMethod`, `Servings`, `Calories`, `Proteins`, `Fats`, `Carbohydrates`), `MealItemIngredients` (`MealItemIngredient` · `Id`, `MealItemId`, `ProductId`, `Name`, `GramsPerPortion`, `CaloriesPer100Grams`, `ProteinsPer100Grams`, `FatsPer100Grams`, `CarbohydratesPer100Grams`), `ProductFoods` (`ProductFood` · `Id`, `Name`, `Calories`, `Proteins`, `Fats`, `Carbohydrates`).
- **Операции LINQ, EF и сохранения.** `Select`, `AnyAsync`, `AsNoTracking`, `ToListAsync`, `Where`, `Any`, `FirstOrDefault`, `Contains`, `ToLookup`, `SelectMany`, `Distinct`, `ToDictionaryAsync`, `Sum`, `AddRange`, `ToHashSet`, `Count`.
- **Результат.** HTTP 200 с результатом из действия контроллера. В коде видны статусы 200, 404.

<a id="s062"></a>

#### S062 — Чтение оборудования

**Урок 5.1** · базовая · 4 ч на весь урок. **Входные знания.** Уроки 1.2–1.3, связи многие-ко-многим.

- **Вызов.** `GET /api/equipments` · `EquipmentsController.GetEquipments` · [исходник](../FitGy/Controllers/WorkoutController/EquipmentsController.cs#L23) · доступ: открытый.
- **Вход.** параметров предметной области нет.
- **Последовательность.** Применяет входные фильтры и правила видимости, затем материализует ответ. Точный состав проекции и сортировки разобран в указанном уроке.
- **Таблицы и поля.** `Equipment` (`Equipment` · `Id`, `Name`).
- **Операции LINQ, EF и сохранения.** `ToListAsync`, `OrderBy`, `AsNoTracking`.
- **Результат.** `Ok(equipments)`. В коде видны статусы 200.

<a id="s063"></a>

#### S063 — Чтение элемента оборудования

**Урок 5.1** · базовая · 4 ч на весь урок. **Входные знания.** Уроки 1.2–1.3, связи многие-ко-многим.

- **Вызов.** `GET /api/equipments/{id:int}` · `EquipmentsController.GetEquipmentById` · [исходник](../FitGy/Controllers/WorkoutController/EquipmentsController.cs#L34) · доступ: открытый.
- **Вход.** `int id`.
- **Последовательность.** Сужает выборку до указанного ID, проверяет отсутствие записи и возвращает её проекцию.
- **Таблицы и поля.** `Equipment` (`Equipment` · `Id`).
- **Операции LINQ, EF и сохранения.** `FirstOrDefaultAsync`, `AsNoTracking`.
- **Явные ветки проверки.** `NotFound("Оборудование не найдено")`.
- **Результат.** `Ok(equipment)`. В коде видны статусы 200, 404.

<a id="s064"></a>

#### S064 — Создание элемента оборудования

**Урок 5.1** · базовая · 4 ч на весь урок. **Входные знания.** Уроки 1.2–1.3, связи многие-ко-многим.

- **Вызов.** `POST /api/equipments` · `EquipmentsController.CreateEquipment` · [исходник](../FitGy/Controllers/WorkoutController/EquipmentsController.cs#L50) · доступ: Admin.
- **Вход.** `CreateEquipmentRequest request`.
- **Именованные контракты.** [CreateEquipmentRequest](../FitGy/DTOs/Workout/EquipmentsDtos.cs#L3).
- **Последовательность.** Проверяет входные данные и ссылки, создаёт запись с прикладными ограничениями и сохраняет её в EF Core.
- **Таблицы и поля.** `Equipment` (`Equipment` · `Id`, `Name`, `Description`, `Type`).
- **Операции LINQ, EF и сохранения.** `Add`, `SaveChangesAsync`.
- **Явные ветки проверки.** `BadRequest("Укажите название оборудования")`, `BadRequest("Укажите описание оборудования")`, `BadRequest("Укажите тип оборудования")`.
- **Результат.** HTTP 201 с результатом из действия контроллера. В коде видны статусы 201, 400.

<a id="s065"></a>

#### S065 — Изменение элемента оборудования

**Урок 5.1** · базовая · 4 ч на весь урок. **Входные знания.** Уроки 1.2–1.3, связи многие-ко-многим.

- **Вызов.** `PUT /api/equipments/{id:int}` · `EquipmentsController.UpdateEquipment` · [исходник](../FitGy/Controllers/WorkoutController/EquipmentsController.cs#L87) · доступ: Admin.
- **Вход.** `int id`, `CreateEquipmentRequest request`.
- **Именованные контракты.** [CreateEquipmentRequest](../FitGy/DTOs/Workout/EquipmentsDtos.cs#L3).
- **Последовательность.** Загружает целевую запись, проверяет вход и связанные данные, применяет изменения и сохраняет.
- **Таблицы и поля.** `Equipment` (`Equipment` · `Id`, `Name`, `Description`, `Type`).
- **Операции LINQ, EF и сохранения.** `FirstOrDefaultAsync`, `SaveChangesAsync`.
- **Явные ветки проверки.** `BadRequest("Укажите название оборудования")`, `BadRequest("Укажите описание оборудования")`, `BadRequest("Укажите тип оборудования")`, `NotFound("Оборудование не найдено")`.
- **Результат.** `Ok(equipment)`. В коде видны статусы 200, 400, 404.

<a id="s066"></a>

#### S066 — Удаление элемента оборудования

**Урок 5.1** · базовая · 4 ч на весь урок. **Входные знания.** Уроки 1.2–1.3, связи многие-ко-многим.

- **Вызов.** `DELETE /api/equipments/{id:int}` · `EquipmentsController.DeleteEquipment` · [исходник](../FitGy/Controllers/WorkoutController/EquipmentsController.cs#L125) · доступ: Admin.
- **Вход.** `int id`.
- **Последовательность.** Проверяет существование и допустимость удаления с учётом владельца, состояния и связей, затем удаляет запись.
- **Таблицы и поля.** `Equipment` (`Equipment` · `Id`), `TrainingSettings` (`TrainingSettings` · `UserId`, `EquipmentIds`).
- **Операции LINQ, EF и сохранения.** `FirstOrDefaultAsync`, `AnyAsync`, `Contains`, `Remove`, `SaveChangesAsync`.
- **Явные ветки проверки.** `NotFound("Оборудование не найдено")`, `Conflict("Инвентарь указан в анкете тренировок пользователя.")`, `Conflict("Инвентарь используется в упражнении.")`.
- **Результат.** `NoContent()`. В коде видны статусы 204, 404, 409.

<a id="s067"></a>

#### S067 — Чтение упражнений

**Урок 5.1** · базовая · 4 ч на весь урок. **Входные знания.** Уроки 1.2–1.3, связи многие-ко-многим.

- **Вызов.** `GET /api/exercises` · `ExercisesController.GetExercises` · [исходник](../FitGy/Controllers/WorkoutController/ExercisesController.cs#L27) · доступ: открытый.
- **Вход.** `string? search = null`, `int? muscleId = null`, `int? muscleGroupId = null`, `int? equipmentId = null`, `string? difficultyLevel = null`, `string? status = null`, `bool? isBodyweight = null`, `bool primaryOnly = false`.
- **Последовательность.** Применяет входные фильтры и правила видимости, затем материализует ответ. Точный состав проекции и сортировки разобран в указанном уроке.
- **Методы контроллера.** `Responses`.
- **Таблицы и поля.** `Exercises` (`Exercise` · `Id`, `Name`, `Description`, `ExecutionTechnique`, `DifficultyLevel`, `Status`, `MovementType`, `LoadType`, `IsBodyweight`), `ExerciseMuscles` (`ExerciseMuscle` · `ExerciseId`, `MuscleId`, `IsPrimary`), `Muscles` (`Muscle` · `Id`, `Name`, `Description`, `MuscleGroupId`), `ExerciseEquipments` (`ExerciseEquipment` · `ExerciseId`, `EquipmentId`).
- **Операции LINQ, EF и сохранения.** `AsNoTracking`, `Where`, `Any`, `ToListAsync`, `ThenBy`, `OrderBy`, `Select`, `AsSplitQuery`.
- **Результат.** `Ok(exercises)`. В коде видны статусы 200.

<a id="s068"></a>

#### S068 — Чтение упражнения

**Урок 5.1** · базовая · 4 ч на весь урок. **Входные знания.** Уроки 1.2–1.3, связи многие-ко-многим.

- **Вызов.** `GET /api/exercises/{id:int}` · `ExercisesController.GetExerciseById` · [исходник](../FitGy/Controllers/WorkoutController/ExercisesController.cs#L61) · доступ: открытый.
- **Вход.** `int id`.
- **Последовательность.** Сужает выборку до указанного ID, проверяет отсутствие записи и возвращает её проекцию.
- **Методы контроллера.** `Responses`.
- **Таблицы и поля.** `Exercises` (`Exercise` · `Id`, `Name`, `Description`, `ExecutionTechnique`, `DifficultyLevel`, `Status`, `MovementType`, `LoadType`, `IsBodyweight`), `ExerciseMuscles` (`ExerciseMuscle` · `ExerciseId`, `MuscleId`, `IsPrimary`), `ExerciseEquipments` (`ExerciseEquipment` · `ExerciseId`, `EquipmentId`).
- **Операции LINQ, EF и сохранения.** `FirstOrDefaultAsync`, `Where`, `AsNoTracking`, `Select`, `AsSplitQuery`, `OrderBy`.
- **Результат.** `exercise is null ? NotFound("Упражнение не найдено") : Ok(exercise)`. В коде видны статусы 200, 404.

<a id="s069"></a>

#### S069 — Создание упражнения

**Урок 5.1** · базовая · 4 ч на весь урок. **Входные знания.** Уроки 1.2–1.3, связи многие-ко-многим.

- **Вызов.** `POST /api/exercises` · `ExercisesController.CreateExercise` · [исходник](../FitGy/Controllers/WorkoutController/ExercisesController.cs#L133) · доступ: Admin.
- **Вход.** `CreateExerciseRequest request`.
- **Именованные контракты.** [CreateExerciseRequest](../FitGy/DTOs/Workout/ExercisesDtos.cs#L3).
- **Последовательность.** Проверяет входные данные и ссылки, создаёт запись с прикладными ограничениями и сохраняет её в EF Core.
- **Методы контроллера.** `ValidateAsync`, `NormalizeStatus`, `ApplyFields`, `AddReferences`, `Responses`.
- **Таблицы и поля.** `Exercises` (`Exercise` · `Id`, `Name`, `Description`, `ExecutionTechnique`, `DifficultyLevel`, `Status`, `MovementType`, `LoadType`, `IsBodyweight`), `Muscles` (`Muscle` · `Id`, `Name`, `Description`), `Equipment` (`Equipment` · `Id`, `Name`, `Description`), `ExerciseMuscles` (`ExerciseMuscle` · `ExerciseId`, `MuscleId`, `IsPrimary`), `ExerciseEquipments` (`ExerciseEquipment` · `ExerciseId`, `EquipmentId`).
- **Операции LINQ, EF и сохранения.** `BeginTransactionAsync`, `Add`, `SaveChangesAsync`, `SingleAsync`, `Where`, `AsNoTracking`, `CommitAsync`, `Any`, `Count`, `Distinct`, `CountAsync`, `Contains`, `Select`, `AsSplitQuery`, `OrderBy`.
- **Явные ветки проверки.** `BadRequest(error)`.
- **Результат.** `CreatedAtAction(nameof(GetExerciseById), new { id = exercise.Id }, response)`. В коде видны статусы 201, 400.

<a id="s070"></a>

#### S070 — Изменение упражнения

**Урок 5.1** · базовая · 4 ч на весь урок. **Входные знания.** Уроки 1.2–1.3, связи многие-ко-многим.

- **Вызов.** `PUT /api/exercises/{id:int}` · `ExercisesController.UpdateExercise` · [исходник](../FitGy/Controllers/WorkoutController/ExercisesController.cs#L151) · доступ: Admin.
- **Вход.** `int id`, `CreateExerciseRequest request`.
- **Именованные контракты.** [CreateExerciseRequest](../FitGy/DTOs/Workout/ExercisesDtos.cs#L3).
- **Последовательность.** Загружает целевую запись, проверяет вход и связанные данные, применяет изменения и сохраняет.
- **Методы контроллера.** `ValidateAsync`, `NormalizeStatus`, `ApplyFields`, `AddReferences`, `Responses`.
- **Таблицы и поля.** `Exercises` (`Exercise` · `Id`, `Name`, `Description`, `ExecutionTechnique`, `DifficultyLevel`, `Status`, `MovementType`, `LoadType`, `IsBodyweight`), `ExerciseMuscles` (`ExerciseMuscle` · `ExerciseId`, `MuscleId`, `IsPrimary`), `ExerciseEquipments` (`ExerciseEquipment` · `ExerciseId`, `EquipmentId`), `Muscles` (`Muscle` · `Id`, `Name`, `Description`), `Equipment` (`Equipment` · `Id`, `Name`, `Description`).
- **Операции LINQ, EF и сохранения.** `BeginTransactionAsync`, `FirstOrDefaultAsync`, `ExecuteDeleteAsync`, `Where`, `SaveChangesAsync`, `SingleAsync`, `AsNoTracking`, `CommitAsync`, `Any`, `Count`, `Distinct`, `CountAsync`, `Contains`, `Add`, `Select`, `AsSplitQuery`, `OrderBy`.
- **Явные ветки проверки.** `BadRequest(error)`, `NotFound("Упражнение не найдено")`.
- **Результат.** `Ok(response)`. В коде видны статусы 200, 400, 404.

<a id="s071"></a>

#### S071 — Удаление упражнения

**Урок 5.1** · базовая · 4 ч на весь урок. **Входные знания.** Уроки 1.2–1.3, связи многие-ко-многим.

- **Вызов.** `DELETE /api/exercises/{id:int}` · `ExercisesController.DeleteExercise` · [исходник](../FitGy/Controllers/WorkoutController/ExercisesController.cs#L170) · доступ: Admin.
- **Вход.** `int id`.
- **Последовательность.** Проверяет существование и допустимость удаления с учётом владельца, состояния и связей, затем удаляет запись.
- **Таблицы и поля.** `Exercises` (`Exercise` · `Id`), `PlanWorkouts` (`PlanWorkout` · `Id`, `ExerciseId`), `WorkoutResults` (`WorkoutResult` · `Id`, `ExerciseId`).
- **Операции LINQ, EF и сохранения.** `FirstOrDefaultAsync`, `AnyAsync`, `Remove`, `SaveChangesAsync`.
- **Явные ветки проверки.** `NotFound("Упражнение не найдено")`, `Conflict("Нельзя удалить упражнение, которое используется в тренировках")`.
- **Результат.** `NoContent()`. В коде видны статусы 204, 404, 409.

<a id="s072"></a>

#### S072 — Чтение мышечных групп

**Урок 5.1** · базовая · 4 ч на весь урок. **Входные знания.** Уроки 1.2–1.3, связи многие-ко-многим.

- **Вызов.** `GET /api/muscle-groups` · `MuscleGroupsController.GetMuscleGroups` · [исходник](../FitGy/Controllers/WorkoutController/MuscleGroupsController.cs#L22) · доступ: открытый.
- **Вход.** параметров предметной области нет.
- **Последовательность.** Применяет входные фильтры и правила видимости, затем материализует ответ. Точный состав проекции и сортировки разобран в указанном уроке.
- **Таблицы и поля.** `MuscleGroups` (`MuscleGroup` · `Id`, `Name`).
- **Операции LINQ, EF и сохранения.** `ToListAsync`, `OrderBy`, `AsNoTracking`.
- **Результат.** `Ok(muscleGroups)`. В коде видны статусы 200.

<a id="s073"></a>

#### S073 — Чтение мышечной группы

**Урок 5.1** · базовая · 4 ч на весь урок. **Входные знания.** Уроки 1.2–1.3, связи многие-ко-многим.

- **Вызов.** `GET /api/muscle-groups/{id:int}` · `MuscleGroupsController.GetMuscleGroupById` · [исходник](../FitGy/Controllers/WorkoutController/MuscleGroupsController.cs#L33) · доступ: открытый.
- **Вход.** `int id`.
- **Последовательность.** Сужает выборку до указанного ID, проверяет отсутствие записи и возвращает её проекцию.
- **Таблицы и поля.** `MuscleGroups` (`MuscleGroup` · `Id`).
- **Операции LINQ, EF и сохранения.** `FirstOrDefaultAsync`, `AsNoTracking`.
- **Явные ветки проверки.** `NotFound("Группа мышц не найдена")`.
- **Результат.** `Ok(muscleGroup)`. В коде видны статусы 200, 404.

<a id="s074"></a>

#### S074 — Создание мышечной группы

**Урок 5.1** · базовая · 4 ч на весь урок. **Входные знания.** Уроки 1.2–1.3, связи многие-ко-многим.

- **Вызов.** `POST /api/muscle-groups` · `MuscleGroupsController.CreateMuscleGroup` · [исходник](../FitGy/Controllers/WorkoutController/MuscleGroupsController.cs#L49) · доступ: Admin.
- **Вход.** `CreateMuscleGroupRequest request`.
- **Именованные контракты.** [CreateMuscleGroupRequest](../FitGy/DTOs/Workout/MuscleGroupsDtos.cs#L3).
- **Последовательность.** Проверяет входные данные и ссылки, создаёт запись с прикладными ограничениями и сохраняет её в EF Core.
- **Таблицы и поля.** `MuscleGroups` (`MuscleGroup` · `Id`, `Name`, `Description`, `Location`).
- **Операции LINQ, EF и сохранения.** `Add`, `SaveChangesAsync`.
- **Явные ветки проверки.** `BadRequest("Укажите название группы мышц")`, `BadRequest("Укажите описание группы мышц")`, `BadRequest("Укажите расположение группы мышц")`.
- **Результат.** HTTP 201 с результатом из действия контроллера. В коде видны статусы 201, 400.

<a id="s075"></a>

#### S075 — Изменение мышечной группы

**Урок 5.1** · базовая · 4 ч на весь урок. **Входные знания.** Уроки 1.2–1.3, связи многие-ко-многим.

- **Вызов.** `PUT /api/muscle-groups/{id:int}` · `MuscleGroupsController.UpdateMuscleGroup` · [исходник](../FitGy/Controllers/WorkoutController/MuscleGroupsController.cs#L86) · доступ: Admin.
- **Вход.** `int id`, `CreateMuscleGroupRequest request`.
- **Именованные контракты.** [CreateMuscleGroupRequest](../FitGy/DTOs/Workout/MuscleGroupsDtos.cs#L3).
- **Последовательность.** Загружает целевую запись, проверяет вход и связанные данные, применяет изменения и сохраняет.
- **Таблицы и поля.** `MuscleGroups` (`MuscleGroup` · `Id`, `Name`, `Description`, `Location`).
- **Операции LINQ, EF и сохранения.** `FirstOrDefaultAsync`, `SaveChangesAsync`.
- **Явные ветки проверки.** `BadRequest("Укажите название группы мышц")`, `BadRequest("Укажите описание группы мышц")`, `BadRequest("Укажите расположение группы мышц")`, `NotFound("Группа мышц не найдена")`.
- **Результат.** `Ok(muscleGroup)`. В коде видны статусы 200, 400, 404.

<a id="s076"></a>

#### S076 — Удаление мышечной группы

**Урок 5.1** · базовая · 4 ч на весь урок. **Входные знания.** Уроки 1.2–1.3, связи многие-ко-многим.

- **Вызов.** `DELETE /api/muscle-groups/{id:int}` · `MuscleGroupsController.DeleteMuscleGroup` · [исходник](../FitGy/Controllers/WorkoutController/MuscleGroupsController.cs#L124) · доступ: Admin.
- **Вход.** `int id`.
- **Последовательность.** Проверяет существование и допустимость удаления с учётом владельца, состояния и связей, затем удаляет запись.
- **Таблицы и поля.** `MuscleGroups` (`MuscleGroup` · `Id`), `Muscles` (`Muscle` · `Id`, `MuscleGroupId`).
- **Операции LINQ, EF и сохранения.** `FirstOrDefaultAsync`, `AnyAsync`, `Remove`, `SaveChangesAsync`.
- **Явные ветки проверки.** `NotFound("Группа мышц не найдена")`, `Conflict("Нельзя удалить группу мышц, содержащую мышцы")`.
- **Результат.** `NoContent()`. В коде видны статусы 204, 404, 409.

<a id="s077"></a>

#### S077 — Чтение мышц

**Урок 5.1** · базовая · 4 ч на весь урок. **Входные знания.** Уроки 1.2–1.3, связи многие-ко-многим.

- **Вызов.** `GET /api/muscles` · `MusclesController.GetMuscles` · [исходник](../FitGy/Controllers/WorkoutController/MusclesController.cs#L22) · доступ: открытый.
- **Вход.** параметров предметной области нет.
- **Последовательность.** Применяет входные фильтры и правила видимости, затем материализует ответ. Точный состав проекции и сортировки разобран в указанном уроке.
- **Таблицы и поля.** `Muscles` (`Muscle` · `Id`, `Name`, `Description`, `Location`, `MuscleGroupId`).
- **Операции LINQ, EF и сохранения.** `ToListAsync`, `Select`, `ThenBy`, `OrderBy`, `AsNoTracking`.
- **Результат.** `Ok(muscles)`. В коде видны статусы 200.

<a id="s078"></a>

#### S078 — Чтение мышцы

**Урок 5.1** · базовая · 4 ч на весь урок. **Входные знания.** Уроки 1.2–1.3, связи многие-ко-многим.

- **Вызов.** `GET /api/muscles/{id:int}` · `MusclesController.GetMuscleById` · [исходник](../FitGy/Controllers/WorkoutController/MusclesController.cs#L42) · доступ: открытый.
- **Вход.** `int id`.
- **Последовательность.** Сужает выборку до указанного ID, проверяет отсутствие записи и возвращает её проекцию.
- **Таблицы и поля.** `Muscles` (`Muscle` · `Id`, `Name`, `Description`, `Location`, `MuscleGroupId`).
- **Операции LINQ, EF и сохранения.** `FirstOrDefaultAsync`, `Select`, `Where`, `AsNoTracking`.
- **Явные ветки проверки.** `NotFound("Мышца не найдена")`.
- **Результат.** `Ok(muscle)`. В коде видны статусы 200, 404.

<a id="s079"></a>

#### S079 — Создание мышцы

**Урок 5.1** · базовая · 4 ч на весь урок. **Входные знания.** Уроки 1.2–1.3, связи многие-ко-многим.

- **Вызов.** `POST /api/muscles` · `MusclesController.CreateMuscle` · [исходник](../FitGy/Controllers/WorkoutController/MusclesController.cs#L67) · доступ: Admin.
- **Вход.** `CreateMuscleRequest request`.
- **Именованные контракты.** [CreateMuscleRequest](../FitGy/DTOs/Workout/MusclesDtos.cs#L3).
- **Последовательность.** Проверяет входные данные и ссылки, создаёт запись с прикладными ограничениями и сохраняет её в EF Core.
- **Таблицы и поля.** `MuscleGroups` (`MuscleGroup` · `Id`, `Name`, `Description`, `Location`), `Muscles` (`Muscle` · `Id`, `Name`, `Description`, `Location`, `MuscleGroupId`).
- **Операции LINQ, EF и сохранения.** `AnyAsync`, `Add`, `SaveChangesAsync`.
- **Явные ветки проверки.** `BadRequest("Укажите название мышцы")`, `BadRequest("Укажите описание мышцы")`, `BadRequest("Укажите расположение мышцы")`, `BadRequest("Указанная группа мышц не существует")`.
- **Результат.** HTTP 201 с результатом из действия контроллера. В коде видны статусы 201, 400.

<a id="s080"></a>

#### S080 — Изменение мышцы

**Урок 5.1** · базовая · 4 ч на весь урок. **Входные знания.** Уроки 1.2–1.3, связи многие-ко-многим.

- **Вызов.** `PUT /api/muscles/{id:int}` · `MusclesController.UpdateMuscle` · [исходник](../FitGy/Controllers/WorkoutController/MusclesController.cs#L120) · доступ: Admin.
- **Вход.** `int id`, `CreateMuscleRequest request`.
- **Именованные контракты.** [CreateMuscleRequest](../FitGy/DTOs/Workout/MusclesDtos.cs#L3).
- **Последовательность.** Загружает целевую запись, проверяет вход и связанные данные, применяет изменения и сохраняет.
- **Таблицы и поля.** `Muscles` (`Muscle` · `Id`, `Name`, `Description`, `Location`, `MuscleGroupId`), `MuscleGroups` (`MuscleGroup` · `Id`, `Name`, `Description`, `Location`).
- **Операции LINQ, EF и сохранения.** `FirstOrDefaultAsync`, `AnyAsync`, `SaveChangesAsync`.
- **Явные ветки проверки.** `BadRequest("Укажите название мышцы")`, `BadRequest("Укажите описание мышцы")`, `BadRequest("Укажите расположение мышцы")`, `NotFound("Мышца не найдена")`, `BadRequest("Указанная группа мышц не существует")`.
- **Результат.** HTTP 200 с результатом из действия контроллера. В коде видны статусы 200, 400, 404.

<a id="s081"></a>

#### S081 — Удаление мышцы

**Урок 5.1** · базовая · 4 ч на весь урок. **Входные знания.** Уроки 1.2–1.3, связи многие-ко-многим.

- **Вызов.** `DELETE /api/muscles/{id:int}` · `MusclesController.DeleteMuscle` · [исходник](../FitGy/Controllers/WorkoutController/MusclesController.cs#L174) · доступ: Admin.
- **Вход.** `int id`.
- **Последовательность.** Проверяет существование и допустимость удаления с учётом владельца, состояния и связей, затем удаляет запись.
- **Таблицы и поля.** `Muscles` (`Muscle` · `Id`).
- **Операции LINQ, EF и сохранения.** `FirstOrDefaultAsync`, `Remove`, `SaveChangesAsync`.
- **Явные ветки проверки.** `NotFound("Мышца не найдена")`.
- **Результат.** `NoContent()`. В коде видны статусы 204, 404.

<a id="s082"></a>

#### S082 — Поиск активных упражнений с фильтрами

**Урок 5.2** · средняя · 3 ч на весь урок. **Входные знания.** Урок 5.1, фильтры и файловый ввод.

- **Вызов.** `GET /api/exercise-library` · `ExerciseLibraryController.Search` · [исходник](../FitGy/Controllers/WorkoutController/ExerciseLibraryController.cs#L16) · доступ: открытый.
- **Вход.** `string? search`, `int? muscleId`, `int? equipmentId`, `bool primaryOnly = false`, `int? muscleGroupId = null`, `string? difficultyLevel = null`.
- **Последовательность.** Применяет входные фильтры и правила видимости, затем материализует ответ. Точный состав проекции и сортировки разобран в указанном уроке.
- **Связанные вызовы.** [ExerciseSelectionService.Normalize](../FitGy/Services/WorkoutService/ExerciseSelectionService.cs#L26), [ExerciseSelectionService.CanonicalName](../FitGy/Services/WorkoutService/ExerciseSelectionService.cs#L105).
- **Таблицы и поля.** `Exercises` (`Exercise` · `Id`, `Name`, `Description`, `ExecutionTechnique`, `DifficultyLevel`, `Status`, `MovementType`, `LoadType`, `IsBodyweight`), `ExerciseEquipments` (`ExerciseEquipment` · `ExerciseId`, `EquipmentId`), `ExerciseMuscles` (`ExerciseMuscle` · `ExerciseId`, `MuscleId`, `IsPrimary`), `Muscles` (`Muscle` · `Id`, `Name`, `Description`, `MuscleGroupId`), `Equipment` (`Equipment` · `Id`, `Name`, `Description`).
- **Операции LINQ, EF и сохранения.** `AsSplitQuery`, `AsNoTracking`, `Where`, `Contains`, `Any`, `ToListAsync`, `Select`, `ThenBy`, `OrderBy`.
- **Явные ветки проверки.** `BadRequest("muscleId должен быть положительным.")`, `BadRequest("equipmentId должен быть положительным.")`, `BadRequest("muscleGroupId должен быть положительным.")`.
- **Результат.** `Ok(items)`. В коде видны статусы 200, 400.

<a id="s083"></a>

#### S083 — Подбор каталога упражнений по мышце

**Урок 5.2** · средняя · 3 ч на весь урок. **Входные знания.** Урок 5.1, фильтры и файловый ввод.

- **Вызов.** `GET /api/exercise-library/muscles/{muscleId:int}/exercises` · `ExerciseLibraryController.GetByMuscle` · [исходник](../FitGy/Controllers/WorkoutController/ExerciseLibraryController.cs#L72) · доступ: открытый.
- **Вход.** `int muscleId`.
- **Последовательность.** Вызов Search с заданной мышцей и остальными фильтрами по умолчанию.
- **Связанные вызовы.** [ExerciseSelectionService.Normalize](../FitGy/Services/WorkoutService/ExerciseSelectionService.cs#L26), [ExerciseSelectionService.CanonicalName](../FitGy/Services/WorkoutService/ExerciseSelectionService.cs#L105).
- **Методы контроллера.** `Search`.
- **Таблицы и поля.** `Exercises` (`Exercise` · `Id`, `Name`, `Description`, `ExecutionTechnique`, `DifficultyLevel`, `Status`, `MovementType`, `LoadType`, `IsBodyweight`), `ExerciseEquipments` (`ExerciseEquipment` · `ExerciseId`, `EquipmentId`), `ExerciseMuscles` (`ExerciseMuscle` · `ExerciseId`, `MuscleId`, `IsPrimary`), `Muscles` (`Muscle` · `Id`, `Name`, `Description`, `MuscleGroupId`), `Equipment` (`Equipment` · `Id`, `Name`, `Description`).
- **Операции LINQ, EF и сохранения.** `AsSplitQuery`, `AsNoTracking`, `Where`, `Contains`, `Any`, `ToListAsync`, `Select`, `ThenBy`, `OrderBy`.
- **Явные ветки проверки.** `BadRequest("muscleId должен быть положительным.")`, `BadRequest("equipmentId должен быть положительным.")`, `BadRequest("muscleGroupId должен быть положительным.")`.
- **Результат.** проекция Search, отфильтрованная по muscleId. В коде видны статусы 200, 400.

<a id="s084"></a>

#### S084 — Каталог имён объектов с привязками

**Урок 5.2** · средняя · 3 ч на весь урок. **Входные знания.** Урок 5.1, фильтры и файловый ввод.

- **Вызов.** `GET /api/muscle-model/catalog` · `MuscleModelController.GetCatalog` · [исходник](../FitGy/Controllers/WorkoutController/MuscleModelController.cs#L30) · доступ: открытый.
- **Вход.** параметров предметной области нет.
- **Последовательность.** Применяет входные фильтры и правила видимости, затем материализует ответ. Точный состав проекции и сортировки разобран в указанном уроке.
- **Связанные вызовы.** [MuscleModelCatalog.LoadAsync](../FitGy/Data/MuscleModelCatalog.cs#L10).
- **Методы контроллера.** `LoadCatalogAsync`.
- **Таблицы и поля.** `MuscleModelMappings` (`MuscleModelMapping` · `ObjectName`, `MuscleId`).
- **Операции LINQ, EF и сохранения.** `ToDictionaryAsync`, `AsNoTracking`, `Select`.
- **Результат.** `Ok(parts.Select(p => new`. В коде видны статусы 200.

<a id="s085"></a>

#### S085 — Описание объекта, его мышца и упражнения

**Урок 5.2** · средняя · 3 ч на весь урок. **Входные знания.** Урок 5.1, фильтры и файловый ввод.

- **Вызов.** `GET /api/muscle-model/objects/{objectName}` · `MuscleModelController.GetObject` · [исходник](../FitGy/Controllers/WorkoutController/MuscleModelController.cs#L43) · доступ: открытый.
- **Вход.** `string objectName`.
- **Последовательность.** Применяет входные фильтры и правила видимости, затем материализует ответ. Точный состав проекции и сортировки разобран в указанном уроке.
- **Связанные вызовы.** [MuscleModelCatalog.LoadAsync](../FitGy/Data/MuscleModelCatalog.cs#L10).
- **Методы контроллера.** `LoadCatalogAsync`.
- **Таблицы и поля.** `MuscleModelMappings` (`MuscleModelMapping` · `ObjectName`, `MuscleId`), `Muscles` (`Muscle` · `Id`, `Name`, `Description`, `Location`, `MuscleGroupId`), `MuscleGroups` (`MuscleGroup` · `Id`, `Name`, `Description`, `Location`), `ExerciseMuscles` (`ExerciseMuscle` · `ExerciseId`, `MuscleId`, `IsPrimary`), `Exercises` (`Exercise` · `Id`, `Name`, `Description`, `DifficultyLevel`, `Status`).
- **Операции LINQ, EF и сохранения.** `FirstOrDefault`, `SingleOrDefaultAsync`, `AsNoTracking`, `ToListAsync`.
- **Явные ветки проверки.** `NotFound("Объект отсутствует в модели.")`.
- **Результат.** `Ok(new { Part = part, Muscle = (object?)null, Exercises = Array.Empty<object>() })`, `Ok(new { Part = part, Muscle = (object)muscle, Exercises = (object)exercises })`. В коде видны статусы 200, 404.

<a id="s086"></a>

#### S086 — Сохранение либо снятие привязки объекта

**Урок 5.2** · средняя · 3 ч на весь урок. **Входные знания.** Урок 5.1, фильтры и файловый ввод.

- **Вызов.** `PUT /api/muscle-model/mappings/{objectName}` · `MuscleModelController.SaveMapping` · [исходник](../FitGy/Controllers/WorkoutController/MuscleModelController.cs#L72) · доступ: Admin.
- **Вход.** `string objectName`, `SaveMappingRequest request`.
- **Именованные контракты.** [SaveMappingRequest](../FitGy/DTOs/Workout/MuscleModelDtos.cs#L3).
- **Последовательность.** Проверяет условия вызова, выполняет операции из списка ниже и формирует ответ. Правила перехода и граничные случаи разобраны в уроке.
- **Связанные вызовы.** [MuscleModelCatalog.LoadAsync](../FitGy/Data/MuscleModelCatalog.cs#L10).
- **Методы контроллера.** `LoadCatalogAsync`.
- **Таблицы и поля.** `Muscles` (`Muscle` · `Id`), `MuscleModelMappings` (`MuscleModelMapping` · `ObjectName`, `MuscleId`).
- **Операции LINQ, EF и сохранения.** `Any`, `AnyAsync`, `FirstOrDefaultAsync`, `Remove`, `Add`, `SaveChangesAsync`.
- **Явные ветки проверки.** `NotFound("Объект отсутствует в модели.")`, `BadRequest("Идентификатор мышцы должен быть положительным.")`, `BadRequest("Указанной мышцы нет в справочнике.")`.
- **Результат.** `Ok(new { ObjectName = objectName, request.MuscleId })`. В коде видны статусы 200, 400, 404.

<a id="s087"></a>

#### S087 — Чтение тренировочной анкеты

**Урок 5.3** · средняя · 3 ч на весь урок. **Входные знания.** Урок 5.1, DateOnly и массивы PostgreSQL.

- **Вызов.** `GET /api/training-settings` · `TrainingSettingsController.Get` · [исходник](../FitGy/Controllers/WorkoutController/TrainingSettingsController.cs#L27) · доступ: вход.
- **Вход.** параметров предметной области нет.
- **Последовательность.** Применяет входные фильтры и правила видимости, затем материализует ответ. Точный состав проекции и сортировки разобран в указанном уроке.
- **Методы контроллера.** `ToResponse`.
- **Таблицы и поля.** `TrainingSettings` (`TrainingSettings` · `UserId`, `Goal`, `FitnessLevel`, `TrainingLocation`, `DaysPerWeek`, `SessionDurationMinutes`, `TrainingDays`, `EquipmentIds`, `Restrictions`, `UpdatedAtUtc`).
- **Операции LINQ, EF и сохранения.** `SingleOrDefaultAsync`, `AsNoTracking`.
- **Явные ветки проверки.** `Unauthorized()`.
- **Результат.** `settings is null ? NotFound("Анкета тренировок ещё не заполнена.") : Ok(ToResponse(settings))`. В коде видны статусы 200, 401, 404.

<a id="s088"></a>

#### S088 — Проверка и сохранение тренировочной анкеты

**Урок 5.3** · средняя · 3 ч на весь урок. **Входные знания.** Урок 5.1, DateOnly и массивы PostgreSQL.

- **Вызов.** `PUT /api/training-settings` · `TrainingSettingsController.Save` · [исходник](../FitGy/Controllers/WorkoutController/TrainingSettingsController.cs#L39) · доступ: вход.
- **Вход.** `SaveTrainingSettingsRequest request`.
- **Именованные контракты.** [SaveTrainingSettingsRequest](../FitGy/DTOs/Workout/TrainingSettingsDtos.cs#L3).
- **Последовательность.** Проверяет условия вызова, выполняет операции из списка ниже и формирует ответ. Правила перехода и граничные случаи разобраны в уроке.
- **Методы контроллера.** `ToResponse`.
- **Таблицы и поля.** `Equipment` (`Equipment` · `Id`), `TrainingSettings` (`TrainingSettings` · `UserId`, `Goal`, `FitnessLevel`, `TrainingLocation`, `DaysPerWeek`, `SessionDurationMinutes`, `TrainingDays`, `EquipmentIds`, `Restrictions`, `UpdatedAtUtc`).
- **Операции LINQ, EF и сохранения.** `Contains`, `Any`, `Count`, `Distinct`, `CountAsync`, `AsNoTracking`, `Where`, `Select`, `ExecuteSqlInterpolatedAsync`, `SingleAsync`.
- **Явные ветки проверки.** `Unauthorized()`, `BadRequest("Место тренировок должно быть home или gym.")`, `BadRequest(new { error = "Недопустимая цель.", allowed = Goals.Order().ToArray() })`, `BadRequest(new { error = "Недопустимый уровень подготовки.", allowed = Levels.Order().ToArray() })`, `BadRequest("Частота тренировок должна быть от 1 до 7 дней в неделю.")`, `BadRequest("Продолжительность тренировки должна быть от 15 до 180 минут.")`, `BadRequest("TrainingDays: уникальные числа от 1 до 7; количество должно совпадать с DaysPerWeek.")`, `BadRequest("EquipmentIds: не более 100 уникальных положительных идентификаторов.")`.
- **Результат.** `Ok(ToResponse(saved))`. В коде видны статусы 200, 400, 401.

<a id="s089"></a>

#### S089 — Календарь тренировок и отдыха по анкете

**Урок 5.3** · средняя · 3 ч на весь урок. **Входные знания.** Урок 5.1, DateOnly и массивы PostgreSQL.

- **Вызов.** `GET /api/workout-calendar/preview` · `WorkoutCalendarController.Preview` · [исходник](../FitGy/Controllers/WorkoutController/WorkoutCalendarController.cs#L25) · доступ: вход.
- **Вход.** `DateOnly? startDate`, `int weeks = WorkoutSchedulingService.DefaultProgramWeeks`.
- **Именованные контракты.** [CalendarResponse](../FitGy/Services/WorkoutService/WorkoutCalendarService.cs#L24).
- **Последовательность.** Применяет входные фильтры и правила видимости, затем материализует ответ. Точный состав проекции и сортировки разобран в указанном уроке.
- **Связанные вызовы.** [WorkoutSchedulingService.IsValidStartDate](../FitGy/Services/WorkoutService/WorkoutSchedulingService.cs#L10), [WorkoutCalendarService.Preview](../FitGy/Services/WorkoutService/WorkoutCalendarService.cs#L36), [WorkoutSchedulingService.Schedule](../FitGy/Services/WorkoutService/WorkoutSchedulingService.cs#L29), [WorkoutSchedulingService.IsoDayOfWeek](../FitGy/Services/WorkoutService/WorkoutSchedulingService.cs#L20), [WorkoutCalendarService.Build](../FitGy/Services/WorkoutService/WorkoutCalendarService.cs#L95).
- **Таблицы и поля.** `TrainingSettings` (`TrainingSettings` · `UserId`, `DaysPerWeek`, `SessionDurationMinutes`, `TrainingDays`).
- **Операции LINQ, EF и сохранения.** `SingleOrDefaultAsync`, `AsNoTracking`, `ToHashSet`, `Contains`, `Add`, `Any`, `Count`, `Distinct`.
- **Явные ветки проверки.** `Unauthorized()`, `BadRequest("Укажите продолжительность программы от 1 до 8 недель.")`, `BadRequest("Укажите корректную дату начала в формате yyyy-MM-dd.")`, `Conflict("Сначала заполните анкету: PUT /api/training-settings.")`, `BadRequest(ex.Message)`.
- **Результат.** `Ok(_calendar.Preview(startDate.Value, settings, weeks))`. В коде видны статусы 200, 400, 401, 409.

<a id="s090"></a>

#### S090 — Календарь сохранённой программы и статусы

**Урок 5.3** · средняя · 3 ч на весь урок. **Входные знания.** Урок 5.1, DateOnly и массивы PostgreSQL.

- **Вызов.** `GET /api/workout-calendar/program/{programId:int}` · `WorkoutCalendarController.Program` · [исходник](../FitGy/Controllers/WorkoutController/WorkoutCalendarController.cs#L51) · доступ: вход.
- **Вход.** `int programId`, `DateOnly? asOf = null`.
- **Именованные контракты.** [CalendarResponse](../FitGy/Services/WorkoutService/WorkoutCalendarService.cs#L24).
- **Последовательность.** Читает программу владельца и её тренировки, подставляет статусы из сессий или истории, затем строит полный календарь.
- **Связанные вызовы.** [WorkoutSchedulingService.IsSupportedProgramPeriod](../FitGy/Services/WorkoutService/WorkoutSchedulingService.cs#L14), [WorkoutSchedulingService.IsValidStartDate](../FitGy/Services/WorkoutService/WorkoutSchedulingService.cs#L10), [WorkoutCalendarService.FromSavedProgram](../FitGy/Services/WorkoutService/WorkoutCalendarService.cs#L69), [WorkoutSchedulingService.IsoDayOfWeek](../FitGy/Services/WorkoutService/WorkoutSchedulingService.cs#L20), [WorkoutCalendarService.Build](../FitGy/Services/WorkoutService/WorkoutCalendarService.cs#L95).
- **Таблицы и поля.** `WorkoutPrograms` (`WorkoutProgram` · `Id`, `UserId`, `StartDate`, `EndDate`, `Status`), `Workouts` (`Workout` · `Id`, `Date`, `DurationMinutes`, `SequenceNumber`, `Status`, `WorkoutProgramId`), `WorkoutSessions` (`WorkoutSession` · `Id`, `WorkoutId`, `Status`), `WorkoutResults` (`WorkoutResult` · `Id`, `WorkoutId`).
- **Операции LINQ, EF и сохранения.** `SingleOrDefaultAsync`, `AsNoTracking`, `ToListAsync`, `OrderBy`, `Where`, `ToDictionaryAsync`, `Any`, `Distinct`, `Select`, `ToHashSet`, `Contains`, `GroupBy`, `Count`, `Add`.
- **Явные ветки проверки.** `Unauthorized()`, `NotFound("Программа не найдена.")`, `Conflict("Календарь поддерживает программы продолжительностью от 1 до 8 полных недель.")`, `Conflict(ex.Message)`.
- **Результат.** `Ok(_calendar.FromSavedProgram(program.StartDate, program.EndDate, workouts))`. В коде видны статусы 200, 401, 404, 409.

<a id="s091"></a>

#### S091 — Чтение строк тренировочного плана

**Урок 5.4** · высокая · 5 ч на весь урок. **Входные знания.** Уроки 5.1–5.3, даты, транзакции.

- **Вызов.** `GET /api/plan-workouts` · `PlanWorkoutsController.GetPlanWorkouts` · [исходник](../FitGy/Controllers/WorkoutController/PlanWorkoutsController.cs#L103) · доступ: вход.
- **Вход.** параметров предметной области нет.
- **Последовательность.** Применяет входные фильтры и правила видимости, затем материализует ответ. Точный состав проекции и сортировки разобран в указанном уроке.
- **Методы контроллера.** `OwnedPlans`.
- **Таблицы и поля.** `PlanWorkouts` (`PlanWorkout` · `Id`, `Order`, `WorkoutId`), `Workouts` (`Workout` · `Id`, `WorkoutProgramId`), `WorkoutPrograms` (`WorkoutProgram` · `Id`, `UserId`).
- **Операции LINQ, EF и сохранения.** `ToListAsync`, `ThenBy`, `OrderBy`, `AsNoTracking`, `Select`, `Where`, `Any`.
- **Явные ветки проверки.** `Unauthorized()`.
- **Результат.** `Ok(plans.Select(ToResponse))`. В коде видны статусы 200, 401.

<a id="s092"></a>

#### S092 — Чтение строки тренировочного плана

**Урок 5.4** · высокая · 5 ч на весь урок. **Входные знания.** Уроки 5.1–5.3, даты, транзакции.

- **Вызов.** `GET /api/plan-workouts/{id:int}` · `PlanWorkoutsController.GetPlanWorkoutById` · [исходник](../FitGy/Controllers/WorkoutController/PlanWorkoutsController.cs#L121) · доступ: вход.
- **Вход.** `int id`.
- **Именованные контракты.** [PlanWorkoutResponse](../FitGy/DTOs/Workout/PlanWorkoutsDtos.cs#L15).
- **Последовательность.** Сужает выборку до указанного ID, проверяет отсутствие записи и возвращает её проекцию.
- **Методы контроллера.** `OwnedPlans`, `ToResponse`.
- **Таблицы и поля.** `PlanWorkouts` (`PlanWorkout` · `Id`, `Sets`, `Repetitions`, `RepetitionsMax`, `RepsInReserve`, `Weight`, `Order`, `RestSeconds`, `IsWarmup`, `Notes`, `WorkoutId`), `Workouts` (`Workout` · `Id`, `WorkoutProgramId`), `WorkoutPrograms` (`WorkoutProgram` · `Id`, `UserId`).
- **Операции LINQ, EF и сохранения.** `FirstOrDefaultAsync`, `AsNoTracking`, `Where`, `Any`.
- **Явные ветки проверки.** `Unauthorized()`, `NotFound("Упражнение плана не найдено.")`.
- **Результат.** `Ok(ToResponse(plan))`. В коде видны статусы 200, 401, 404.

<a id="s093"></a>

#### S093 — Создание строки тренировочного плана

**Урок 5.4** · высокая · 5 ч на весь урок. **Входные знания.** Уроки 5.1–5.3, даты, транзакции.

- **Вызов.** `POST /api/plan-workouts` · `PlanWorkoutsController.CreatePlanWorkout` · [исходник](../FitGy/Controllers/WorkoutController/PlanWorkoutsController.cs#L139) · доступ: вход.
- **Вход.** `SavePlanWorkoutRequest request`.
- **Именованные контракты.** [SavePlanWorkoutRequest](../FitGy/DTOs/Workout/PlanWorkoutsDtos.cs#L3), [PlanWorkoutResponse](../FitGy/DTOs/Workout/PlanWorkoutsDtos.cs#L15).
- **Последовательность.** Проверяет входные данные и ссылки, создаёт запись с прикладными ограничениями и сохраняет её в EF Core.
- **Связанные вызовы.** [WorkoutLocks.LockWorkoutAsync](../FitGy/Data/WorkoutLocks.cs#L8), [WorkoutEditingService.HasStartedAsync](../FitGy/Services/WorkoutService/WorkoutEditingService.cs#L131).
- **Методы контроллера.** `Validate`, `AvailableOrder`, `ToResponse`.
- **Таблицы и поля.** `Exercises` (`Exercise` · `Id`), `PlanWorkouts` (`PlanWorkout` · `Id`, `Sets`, `Repetitions`, `RepetitionsMax`, `RepsInReserve`, `Weight`, `Order`, `RestSeconds`, `IsWarmup`, `Notes`, `WorkoutId`), `WorkoutSessions` (`WorkoutSession` · `Id`, `WorkoutId`), `WorkoutResults` (`WorkoutResult` · `Id`, `Sets`, `Repetitions`, `Weight`, `WorkoutId`, `ExerciseId`), `Workouts` (`Workout` · `Id`), `WorkoutPrograms` (`WorkoutProgram` · `Id`).
- **Операции LINQ, EF и сохранения.** `BeginTransactionAsync`, `AnyAsync`, `Add`, `SaveChangesAsync`, `CommitAsync`, `Where`, `MaxAsync`.
- **Явные ветки проверки.** `Unauthorized()`, `BadRequest(error)`, `NotFound("Тренировка не найдена.")`, `Conflict( "Нельзя добавлять упражнения после начала тренировки.")`, `BadRequest("Упражнение не найдено.")`, `Conflict("Упражнение или его позиция уже есть в тренировке.")`.
- **Результат.** HTTP 201 с результатом из действия контроллера. В коде видны статусы 201, 400, 401, 404, 409.

<a id="s094"></a>

#### S094 — Изменение строки тренировочного плана

**Урок 5.4** · высокая · 5 ч на весь урок. **Входные знания.** Уроки 5.1–5.3, даты, транзакции.

- **Вызов.** `PUT /api/plan-workouts/{id:int}` · `PlanWorkoutsController.UpdatePlanWorkout` · [исходник](../FitGy/Controllers/WorkoutController/PlanWorkoutsController.cs#L197) · доступ: вход.
- **Вход.** `int id`, `SavePlanWorkoutRequest request`.
- **Именованные контракты.** [SavePlanWorkoutRequest](../FitGy/DTOs/Workout/PlanWorkoutsDtos.cs#L3), [PlanWorkoutResponse](../FitGy/DTOs/Workout/PlanWorkoutsDtos.cs#L15).
- **Последовательность.** Загружает целевую запись, проверяет вход и связанные данные, применяет изменения и сохраняет.
- **Связанные вызовы.** [WorkoutLocks.LockWorkoutAsync](../FitGy/Data/WorkoutLocks.cs#L8), [WorkoutEditingService.HasStartedAsync](../FitGy/Services/WorkoutService/WorkoutEditingService.cs#L131).
- **Методы контроллера.** `Validate`, `OwnedPlans`, `AvailableOrder`, `ToResponse`.
- **Таблицы и поля.** `Exercises` (`Exercise` · `Id`), `PlanWorkouts` (`PlanWorkout` · `Id`, `Sets`, `Repetitions`, `RepetitionsMax`, `RepsInReserve`, `Weight`, `Order`, `RestSeconds`, `IsWarmup`, `Notes`, `WorkoutId`), `Workouts` (`Workout` · `Id`, `WorkoutProgramId`), `WorkoutPrograms` (`WorkoutProgram` · `Id`, `UserId`), `WorkoutSessions` (`WorkoutSession` · `Id`, `WorkoutId`), `WorkoutResults` (`WorkoutResult` · `Id`, `Sets`, `Repetitions`, `Weight`, `WorkoutId`, `ExerciseId`).
- **Операции LINQ, EF и сохранения.** `BeginTransactionAsync`, `FirstOrDefaultAsync`, `Select`, `Where`, `AsNoTracking`, `OrderBy`, `Distinct`, `AnyAsync`, `SaveChangesAsync`, `CommitAsync`, `Any`, `MaxAsync`.
- **Явные ветки проверки.** `Unauthorized()`, `BadRequest(error)`, `NotFound("Упражнение плана не найдено.")`, `NotFound("Тренировка не найдена.")`, `Conflict( "План упражнения был изменён другим запросом. Повторите операцию.")`, `Conflict( "Нельзя изменять план после начала тренировки.")`, `BadRequest("Упражнение не найдено.")`, `Conflict("Упражнение или его позиция уже есть в тренировке.")`.
- **Результат.** `Ok(ToResponse(plan))`. В коде видны статусы 200, 400, 401, 404, 409.

<a id="s095"></a>

#### S095 — Удаление строки тренировочного плана

**Урок 5.4** · высокая · 5 ч на весь урок. **Входные знания.** Уроки 5.1–5.3, даты, транзакции.

- **Вызов.** `DELETE /api/plan-workouts/{id:int}` · `PlanWorkoutsController.DeletePlanWorkout` · [исходник](../FitGy/Controllers/WorkoutController/PlanWorkoutsController.cs#L299) · доступ: вход.
- **Вход.** `int id`.
- **Последовательность.** Проверяет существование и допустимость удаления с учётом владельца, состояния и связей, затем удаляет запись.
- **Связанные вызовы.** [WorkoutLocks.LockWorkoutAsync](../FitGy/Data/WorkoutLocks.cs#L8), [WorkoutEditingService.HasStartedAsync](../FitGy/Services/WorkoutService/WorkoutEditingService.cs#L131).
- **Методы контроллера.** `OwnedPlans`.
- **Таблицы и поля.** `PlanWorkouts` (`PlanWorkout` · `Id`, `WorkoutId`), `Workouts` (`Workout` · `Id`, `WorkoutProgramId`), `WorkoutPrograms` (`WorkoutProgram` · `Id`, `UserId`), `WorkoutSessions` (`WorkoutSession` · `Id`, `WorkoutId`), `WorkoutResults` (`WorkoutResult` · `Id`, `WorkoutId`).
- **Операции LINQ, EF и сохранения.** `BeginTransactionAsync`, `FirstOrDefaultAsync`, `Select`, `Where`, `AsNoTracking`, `Remove`, `SaveChangesAsync`, `CommitAsync`, `Any`, `AnyAsync`.
- **Явные ветки проверки.** `Unauthorized()`, `NotFound("Упражнение плана не найдено.")`, `NotFound("Тренировка не найдена.")`, `Conflict( "План упражнения был изменён другим запросом. Повторите операцию.")`, `Conflict( "Нельзя удалять упражнения после начала тренировки.")`.
- **Результат.** `NoContent()`. В коде видны статусы 204, 401, 404, 409.

<a id="s096"></a>

#### S096 — Чтение тренировочных программ

**Урок 5.4** · высокая · 5 ч на весь урок. **Входные знания.** Уроки 5.1–5.3, даты, транзакции.

- **Вызов.** `GET /api/workout-programs` · `WorkoutProgramsController.GetWorkoutPrograms` · [исходник](../FitGy/Controllers/WorkoutController/WorkoutProgramsController.cs#L85) · доступ: вход.
- **Вход.** параметров предметной области нет.
- **Именованные контракты.** [WorkoutProgramResponse](../FitGy/DTOs/Workout/WorkoutProgramsDtos.cs#L3).
- **Последовательность.** Применяет входные фильтры и правила видимости, затем материализует ответ. Точный состав проекции и сортировки разобран в указанном уроке.
- **Методы контроллера.** `Project`.
- **Таблицы и поля.** `WorkoutPrograms` (`WorkoutProgram` · `Id`, `UserId`, `Name`, `Goal`, `StartDate`, `EndDate`, `WorkoutsPerWeek`, `Status`, `IsArchived`).
- **Операции LINQ, EF и сохранения.** `OrderByDescending`, `Where`, `AsNoTracking`, `ToListAsync`, `Select`.
- **Явные ветки проверки.** `Unauthorized()`.
- **Результат.** `Ok(programs)`. В коде видны статусы 200, 401.

<a id="s097"></a>

#### S097 — Чтение тренировочной программы

**Урок 5.4** · высокая · 5 ч на весь урок. **Входные знания.** Уроки 5.1–5.3, даты, транзакции.

- **Вызов.** `GET /api/workout-programs/{id:int}` · `WorkoutProgramsController.GetWorkoutProgramById` · [исходник](../FitGy/Controllers/WorkoutController/WorkoutProgramsController.cs#L103) · доступ: вход.
- **Вход.** `int id`.
- **Именованные контракты.** [WorkoutProgramResponse](../FitGy/DTOs/Workout/WorkoutProgramsDtos.cs#L3).
- **Последовательность.** Сужает выборку до указанного ID, проверяет отсутствие записи и возвращает её проекцию.
- **Методы контроллера.** `Project`.
- **Таблицы и поля.** `WorkoutPrograms` (`WorkoutProgram` · `Id`, `UserId`, `Name`, `Goal`, `StartDate`, `EndDate`, `WorkoutsPerWeek`, `Status`, `IsArchived`).
- **Операции LINQ, EF и сохранения.** `Where`, `AsNoTracking`, `FirstOrDefaultAsync`, `Select`.
- **Явные ветки проверки.** `Unauthorized()`, `NotFound("Тренировочная программа не найдена")`.
- **Результат.** `Ok(program)`. В коде видны статусы 200, 401, 404.

<a id="s098"></a>

#### S098 — Создание тренировочной программы

**Урок 5.4** · высокая · 5 ч на весь урок. **Входные знания.** Уроки 5.1–5.3, даты, транзакции.

- **Вызов.** `POST /api/workout-programs` · `WorkoutProgramsController.CreateWorkoutProgram` · [исходник](../FitGy/Controllers/WorkoutController/WorkoutProgramsController.cs#L123) · доступ: вход.
- **Вход.** `CreateWorkoutProgramRequest request`.
- **Именованные контракты.** [CreateWorkoutProgramRequest](../FitGy/DTOs/Workout/WorkoutProgramsDtos.cs#L14), [WorkoutProgramResponse](../FitGy/DTOs/Workout/WorkoutProgramsDtos.cs#L3).
- **Последовательность.** Проверяет входные данные и ссылки, создаёт запись с прикладными ограничениями и сохраняет её в EF Core.
- **Связанные вызовы.** [WorkoutProgramPeriod.LockAsync](../FitGy/Services/WorkoutService/WorkoutProgramPeriod.cs#L10), [WorkoutProgramPeriod.IsOccupiedAsync](../FitGy/Services/WorkoutService/WorkoutProgramPeriod.cs#L13).
- **Методы контроллера.** `ValidateRequest`, `ToResponse`.
- **Таблицы и поля.** `WorkoutPrograms` (`WorkoutProgram` · `Id`, `UserId`, `Name`, `Goal`, `StartDate`, `EndDate`, `WorkoutsPerWeek`, `Status`, `IsArchived`).
- **Операции LINQ, EF и сохранения.** `BeginTransactionAsync`, `Add`, `SaveChangesAsync`, `CommitAsync`, `ExecuteSqlInterpolatedAsync`, `AnyAsync`.
- **Явные ветки проверки.** `Unauthorized()`, `BadRequest(validationError)`, `Conflict(WorkoutProgramPeriod.ConflictMessage)`.
- **Результат.** HTTP 201 с результатом из действия контроллера. В коде видны статусы 201, 400, 401, 409.

<a id="s099"></a>

#### S099 — Изменение тренировочной программы

**Урок 5.4** · высокая · 5 ч на весь урок. **Входные знания.** Уроки 5.1–5.3, даты, транзакции.

- **Вызов.** `PUT /api/workout-programs/{id:int}` · `WorkoutProgramsController.UpdateWorkoutProgram` · [исходник](../FitGy/Controllers/WorkoutController/WorkoutProgramsController.cs#L162) · доступ: вход.
- **Вход.** `int id`, `CreateWorkoutProgramRequest request`.
- **Именованные контракты.** [CreateWorkoutProgramRequest](../FitGy/DTOs/Workout/WorkoutProgramsDtos.cs#L14), [WorkoutProgramResponse](../FitGy/DTOs/Workout/WorkoutProgramsDtos.cs#L3).
- **Последовательность.** Загружает целевую запись, проверяет вход и связанные данные, применяет изменения и сохраняет.
- **Связанные вызовы.** [WorkoutProgramPeriod.LockAsync](../FitGy/Services/WorkoutService/WorkoutProgramPeriod.cs#L10), [WorkoutProgramPeriod.IsOccupiedAsync](../FitGy/Services/WorkoutService/WorkoutProgramPeriod.cs#L13).
- **Методы контроллера.** `ValidateRequest`, `ToResponse`.
- **Таблицы и поля.** `WorkoutPrograms` (`WorkoutProgram` · `Id`, `UserId`, `Name`, `Goal`, `StartDate`, `EndDate`, `WorkoutsPerWeek`, `Status`, `IsArchived`), `Workouts` (`Workout` · `Id`, `Status`, `WorkoutProgramId`).
- **Операции LINQ, EF и сохранения.** `BeginTransactionAsync`, `FirstOrDefaultAsync`, `AnyAsync`, `SaveChangesAsync`, `CommitAsync`, `ExecuteSqlInterpolatedAsync`.
- **Явные ветки проверки.** `Unauthorized()`, `BadRequest(validationError)`, `NotFound("Тренировочная программа не найдена.")`, `Conflict( "Нельзя менять период и частоту программы, " + "в которой уже созданы тренировки.")`, `Conflict(WorkoutProgramPeriod.ConflictMessage)`.
- **Результат.** `Ok(ToResponse(program))`. В коде видны статусы 200, 400, 401, 404, 409.

<a id="s100"></a>

#### S100 — Удаление тренировочной программы

**Урок 5.4** · высокая · 5 ч на весь урок. **Входные знания.** Уроки 5.1–5.3, даты, транзакции.

- **Вызов.** `DELETE /api/workout-programs/{id:int}` · `WorkoutProgramsController.DeleteWorkoutProgram` · [исходник](../FitGy/Controllers/WorkoutController/WorkoutProgramsController.cs#L218) · доступ: вход.
- **Вход.** `int id`.
- **Последовательность.** Проверяет существование и допустимость удаления с учётом владельца, состояния и связей, затем удаляет запись.
- **Таблицы и поля.** `WorkoutPrograms` (`WorkoutProgram` · `Id`, `UserId`), `Workouts` (`Workout` · `Id`, `WorkoutProgramId`).
- **Операции LINQ, EF и сохранения.** `FirstOrDefaultAsync`, `AnyAsync`, `Remove`, `SaveChangesAsync`.
- **Явные ветки проверки.** `Unauthorized()`, `NotFound("Тренировочная программа не найдена")`, `Conflict( "Нельзя удалить программу, содержащую тренировки")`.
- **Результат.** `NoContent()`. В коде видны статусы 204, 401, 404, 409.

<a id="s101"></a>

#### S101 — Чтение тренировок

**Урок 5.4** · высокая · 5 ч на весь урок. **Входные знания.** Уроки 5.1–5.3, даты, транзакции.

- **Вызов.** `GET /api/workouts` · `WorkoutsController.GetWorkouts` · [исходник](../FitGy/Controllers/WorkoutController/WorkoutsController.cs#L84) · доступ: вход.
- **Вход.** параметров предметной области нет.
- **Именованные контракты.** [WorkoutResponse](../FitGy/DTOs/Workout/WorkoutsDtos.cs#L11).
- **Последовательность.** Применяет входные фильтры и правила видимости, затем материализует ответ. Точный состав проекции и сортировки разобран в указанном уроке.
- **Методы контроллера.** `Project`.
- **Таблицы и поля.** `Workouts` (`Workout` · `Id`, `Date`, `DurationMinutes`, `SequenceNumber`, `Status`, `WorkoutProgramId`), `WorkoutPrograms` (`WorkoutProgram` · `Id`, `UserId`, `Status`).
- **Операции LINQ, EF и сохранения.** `OrderBy`, `Where`, `AsNoTracking`, `Any`, `ToListAsync`, `Select`.
- **Явные ветки проверки.** `Unauthorized()`.
- **Результат.** `Ok(workouts)`. В коде видны статусы 200, 401.

<a id="s102"></a>

#### S102 — Чтение тренировки

**Урок 5.4** · высокая · 5 ч на весь урок. **Входные знания.** Уроки 5.1–5.3, даты, транзакции.

- **Вызов.** `GET /api/workouts/{id:int}` · `WorkoutsController.GetWorkoutById` · [исходник](../FitGy/Controllers/WorkoutController/WorkoutsController.cs#L104) · доступ: вход.
- **Вход.** `int id`.
- **Именованные контракты.** [WorkoutResponse](../FitGy/DTOs/Workout/WorkoutsDtos.cs#L11).
- **Последовательность.** Сужает выборку до указанного ID, проверяет отсутствие записи и возвращает её проекцию.
- **Методы контроллера.** `Project`.
- **Таблицы и поля.** `Workouts` (`Workout` · `Id`, `Date`, `DurationMinutes`, `SequenceNumber`, `Status`, `WorkoutProgramId`), `WorkoutPrograms` (`WorkoutProgram` · `Id`, `UserId`, `Status`).
- **Операции LINQ, EF и сохранения.** `Where`, `AsNoTracking`, `Any`, `FirstOrDefaultAsync`, `Select`.
- **Явные ветки проверки.** `Unauthorized()`, `NotFound("Тренировка не найдена")`.
- **Результат.** `Ok(workout)`. В коде видны статусы 200, 401, 404.

<a id="s103"></a>

#### S103 — Создание тренировки

**Урок 5.4** · высокая · 5 ч на весь урок. **Входные знания.** Уроки 5.1–5.3, даты, транзакции.

- **Вызов.** `POST /api/workouts` · `WorkoutsController.CreateWorkout` · [исходник](../FitGy/Controllers/WorkoutController/WorkoutsController.cs#L128) · доступ: вход.
- **Вход.** `CreateWorkoutRequest request`.
- **Именованные контракты.** [CreateWorkoutRequest](../FitGy/DTOs/Workout/WorkoutsDtos.cs#L3), [WorkoutResponse](../FitGy/DTOs/Workout/WorkoutsDtos.cs#L11).
- **Последовательность.** Проверяет входные данные и ссылки, создаёт запись с прикладными ограничениями и сохраняет её в EF Core.
- **Методы контроллера.** `ValidateRequest`, `LockProgramAsync`, `DateOccupiedAsync`, `ToResponse`.
- **Таблицы и поля.** `Workouts` (`Workout` · `Id`, `Date`, `DurationMinutes`, `SequenceNumber`, `Status`, `WorkoutProgramId`), `WorkoutPrograms` (`WorkoutProgram` · `Id`, `UserId`, `StartDate`, `EndDate`, `Status`).
- **Операции LINQ, EF и сохранения.** `BeginTransactionAsync`, `Add`, `SaveChangesAsync`, `CommitAsync`, `ToListAsync`, `AsNoTracking`, `FromSqlInterpolated`, `AnyAsync`.
- **Явные ветки проверки.** `Unauthorized()`, `BadRequest(error)`, `NotFound("Тренировочная программа не найдена")`, `BadRequest( "Дата тренировки должна находиться в периоде программы")`, `Conflict("На эту дату уже запланирована тренировка в программе.")`.
- **Результат.** HTTP 201 с результатом из действия контроллера. В коде видны статусы 201, 400, 401, 404, 409.

<a id="s104"></a>

#### S104 — Изменение тренировки

**Урок 5.4** · высокая · 5 ч на весь урок. **Входные знания.** Уроки 5.1–5.3, даты, транзакции.

- **Вызов.** `PUT /api/workouts/{id:int}` · `WorkoutsController.UpdateWorkout` · [исходник](../FitGy/Controllers/WorkoutController/WorkoutsController.cs#L176) · доступ: вход.
- **Вход.** `int id`, `CreateWorkoutRequest request`.
- **Именованные контракты.** [CreateWorkoutRequest](../FitGy/DTOs/Workout/WorkoutsDtos.cs#L3), [WorkoutResponse](../FitGy/DTOs/Workout/WorkoutsDtos.cs#L11).
- **Последовательность.** Загружает целевую запись, проверяет вход и связанные данные, применяет изменения и сохраняет.
- **Связанные вызовы.** [WorkoutLocks.LockWorkoutAsync](../FitGy/Data/WorkoutLocks.cs#L8).
- **Методы контроллера.** `ValidateRequest`, `LockProgramAsync`, `DateOccupiedAsync`, `ToResponse`.
- **Таблицы и поля.** `WorkoutSessions` (`WorkoutSession` · `Id`, `WorkoutId`, `Status`), `WorkoutResults` (`WorkoutResult` · `Id`, `WorkoutId`), `WorkoutPrograms` (`WorkoutProgram` · `Id`, `UserId`, `StartDate`, `EndDate`, `Status`), `Workouts` (`Workout` · `Id`, `Date`, `DurationMinutes`, `SequenceNumber`, `Status`, `WorkoutProgramId`).
- **Операции LINQ, EF и сохранения.** `BeginTransactionAsync`, `AnyAsync`, `SaveChangesAsync`, `CommitAsync`, `ToListAsync`, `AsNoTracking`, `FromSqlInterpolated`.
- **Явные ветки проверки.** `Unauthorized()`, `BadRequest(error)`, `NotFound("Тренировка не найдена.")`, `Conflict( "Нельзя изменять тренировку после её начала " + "или появления результатов.")`, `NotFound("Тренировочная программа не найдена.")`, `BadRequest( "Дата тренировки должна находиться в периоде программы.")`, `Conflict("На эту дату уже запланирована тренировка в программе.")`.
- **Результат.** `Ok(ToResponse(workout))`. В коде видны статусы 200, 400, 401, 404, 409.

<a id="s105"></a>

#### S105 — Удаление тренировки

**Урок 5.4** · высокая · 5 ч на весь урок. **Входные знания.** Уроки 5.1–5.3, даты, транзакции.

- **Вызов.** `DELETE /api/workouts/{id:int}` · `WorkoutsController.DeleteWorkout` · [исходник](../FitGy/Controllers/WorkoutController/WorkoutsController.cs#L235) · доступ: вход.
- **Вход.** `int id`.
- **Последовательность.** Проверяет существование и допустимость удаления с учётом владельца, состояния и связей, затем удаляет запись.
- **Связанные вызовы.** [WorkoutLocks.LockWorkoutAsync](../FitGy/Data/WorkoutLocks.cs#L8).
- **Таблицы и поля.** `PlanWorkouts` (`PlanWorkout` · `Id`, `WorkoutId`), `WorkoutResults` (`WorkoutResult` · `Id`, `WorkoutId`), `WorkoutSessions` (`WorkoutSession` · `Id`, `WorkoutId`), `Workouts` (`Workout` · `Id`), `WorkoutPrograms` (`WorkoutProgram` · `Id`).
- **Операции LINQ, EF и сохранения.** `BeginTransactionAsync`, `AnyAsync`, `Remove`, `SaveChangesAsync`, `CommitAsync`.
- **Явные ветки проверки.** `Unauthorized()`, `NotFound("Тренировка не найдена")`, `Conflict( "Нельзя удалить тренировку, содержащую " + "упражнения, результаты или тренировочную сессию.")`.
- **Результат.** `NoContent()`. В коде видны статусы 204, 401, 404, 409.

<a id="s106"></a>

#### S106 — Подготовка допустимых упражнений для генератора

**Урок 6.1** · средняя · 4 ч на весь урок. **Входные знания.** Уроки 5.1–5.3, lookup и множества.

- **Точка входа.** [FitGy/Services/WorkoutService/ExerciseSelectionService.cs](../FitGy/Services/WorkoutService/ExerciseSelectionService.cs) · `GetCandidatesAsync → ReadExclusions, HasEquipment, NeedsBench, GetGroups, Classify, CanonicalName` · внутренний запуск.
- **Разбор.** Алгоритм, данные, проверки, практический пример и вопросы приведены в уроке 6.1.

<a id="s107"></a>

#### S107 — Схема тренировок, дозировка и недельный объём

**Урок 6.2** · высокая · 6 ч на весь урок. **Входные знания.** Урок 6.1, сортировка и жадный выбор.

- **Точка входа.** [FitGy/Services/WorkoutService/WorkoutPlanBuilder.cs](../FitGy/Services/WorkoutService/WorkoutPlanBuilder.cs) · `BuildScheme → Slots/SelectExercises → WorkoutProgressionRules.For → EstimateSeconds/CountVolume` · внутренний запуск.
- **Разбор.** Алгоритм, данные, проверки, практический пример и вопросы приведены в уроке 6.2.

<a id="s108"></a>

#### S108 — Предпросмотр сгенерированной программы

**Урок 6.3** · высокая · 3 ч на весь урок. **Входные знания.** Уроки 6.1–6.2, SHA-256 и транзакции.

- **Вызов.** `GET /api/workout-generation/preview` · `WorkoutGenerationController.Preview` · [исходник](../FitGy/Controllers/WorkoutController/WorkoutGenerationController.cs#L15) · доступ: вход.
- **Вход.** `DateOnly? startDate`, `int weeks = WorkoutSchedulingService.DefaultProgramWeeks`, `int variant = 0`, `bool deload = false`, `string? scheme = null`.
- **Именованные контракты.** [PreviewResponse](../FitGy/Services/WorkoutService/WorkoutGenerationService.cs#L23), [Candidate](../FitGy/Services/WorkoutService/ExerciseSelectionService.cs#L15), [Pattern](../FitGy/Services/WorkoutService/ExerciseSelectionService.cs#L9), [Focus](../FitGy/Services/WorkoutService/WorkoutPlanBuilder.cs#L9), [PlannedExercise](../FitGy/Services/WorkoutService/WorkoutGenerationService.cs#L15), [GroupVolume](../FitGy/Services/WorkoutService/WorkoutGenerationService.cs#L21).
- **Последовательность.** Проверяет параметры и готовность анкеты, строит план в памяти и вычисляет отпечаток предпросмотра.
- **Связанные вызовы.** [WorkoutSchedulingService.IsValidStartDate](../FitGy/Services/WorkoutService/WorkoutSchedulingService.cs#L10), [WorkoutGenerationService.SupportsScheme](../FitGy/Services/WorkoutService/WorkoutGenerationService.cs#L29), [WorkoutGenerationService.PreviewAsync](../FitGy/Services/WorkoutService/WorkoutGenerationService.cs#L32), [WorkoutProgressionRules.SupportsGoal](../FitGy/Services/WorkoutService/WorkoutProgressionRules.cs#L9), [ExerciseSelectionService.Level](../FitGy/Services/WorkoutService/ExerciseSelectionService.cs#L18), [ExerciseSelectionService.Normalize](../FitGy/Services/WorkoutService/ExerciseSelectionService.cs#L26), [WorkoutSchedulingService.Schedule](../FitGy/Services/WorkoutService/WorkoutSchedulingService.cs#L29), [WorkoutSchedulingService.IsoDayOfWeek](../FitGy/Services/WorkoutService/WorkoutSchedulingService.cs#L20), [ExerciseSelectionService.GetCandidatesAsync](../FitGy/Services/WorkoutService/ExerciseSelectionService.cs#L47), [ExerciseSelectionService.ReadExclusions](../FitGy/Services/WorkoutService/ExerciseSelectionService.cs#L28), [ExerciseSelectionService.HasEquipment](../FitGy/Services/WorkoutService/ExerciseSelectionService.cs#L44), [ExerciseSelectionService.NeedsBench](../FitGy/Services/WorkoutService/ExerciseSelectionService.cs#L131), [ExerciseSelectionService.GetGroups](../FitGy/Services/WorkoutService/ExerciseSelectionService.cs#L118), [ExerciseSelectionService.Classify](../FitGy/Services/WorkoutService/ExerciseSelectionService.cs#L136), [ExerciseSelectionService.CanonicalName](../FitGy/Services/WorkoutService/ExerciseSelectionService.cs#L105), [WorkoutPlanBuilder.Build](../FitGy/Services/WorkoutService/WorkoutPlanBuilder.cs#L18), [WorkoutPlanBuilder.BuildScheme](../FitGy/Services/WorkoutService/WorkoutPlanBuilder.cs#L79), [WorkoutPlanBuilder.UpperLower](../FitGy/Services/WorkoutService/WorkoutPlanBuilder.cs#L121), [WorkoutPlanBuilder.PushPullLegs](../FitGy/Services/WorkoutService/WorkoutPlanBuilder.cs#L131), [WorkoutPlanBuilder.Previous](../FitGy/Services/WorkoutService/WorkoutPlanBuilder.cs#L140), [WorkoutPlanBuilder.Next](../FitGy/Services/WorkoutService/WorkoutPlanBuilder.cs#L141), [WorkoutPlanBuilder.SelectExercises](../FitGy/Services/WorkoutService/WorkoutPlanBuilder.cs#L176), [WorkoutPlanBuilder.WarmupMinutes](../FitGy/Services/WorkoutService/WorkoutPlanBuilder.cs#L234), [WorkoutPlanBuilder.Slots](../FitGy/Services/WorkoutService/WorkoutPlanBuilder.cs#L154), [WorkoutPlanBuilder.EstimateSeconds](../FitGy/Services/WorkoutService/WorkoutPlanBuilder.cs#L231), [WorkoutPlanBuilder.Title](../FitGy/Services/WorkoutService/WorkoutPlanBuilder.cs#L143), [WorkoutPlanBuilder.Warnings](../FitGy/Services/WorkoutService/WorkoutPlanBuilder.cs#L240), [WorkoutPlanBuilder.Exercise](../FitGy/Services/WorkoutService/WorkoutPlanBuilder.cs#L223), [WorkoutPlanBuilder.WarmupText](../FitGy/Services/WorkoutService/WorkoutPlanBuilder.cs#L236), [WorkoutPlanBuilder.CountVolume](../FitGy/Services/WorkoutService/WorkoutPlanBuilder.cs#L261).
- **Методы контроллера.** `Valid`.
- **Таблицы и поля.** `TrainingSettings` (`TrainingSettings` · `UserId`, `Goal`, `FitnessLevel`, `DaysPerWeek`, `SessionDurationMinutes`, `TrainingDays`, `EquipmentIds`, `Restrictions`), `Equipment` (`Equipment` · `Id`, `Name`), `Exercises` (`Exercise` · `Id`, `Name`, `DifficultyLevel`, `Status`, `MovementType`, `IsBodyweight`), `ExerciseEquipments` (`ExerciseEquipment` · `ExerciseId`, `EquipmentId`), `ExerciseMuscles` (`ExerciseMuscle` · `ExerciseId`, `MuscleId`, `IsPrimary`), `Muscles` (`Muscle` · `Id`, `Name`, `MuscleGroupId`), `MuscleGroups` (`MuscleGroup` · `Id`, `Name`).
- **Операции LINQ, EF и сохранения.** `SingleOrDefaultAsync`, `AsNoTracking`, `Any`, `Count`, `Distinct`, `ToHashSet`, `Contains`, `Add`, `ToListAsync`, `Select`, `Where`, `OrderBy`, `ToLookup`, `Take`, `Sum`, `ThenBy`, `SelectMany`, `OrderByDescending`.
- **Явные ветки проверки.** `Unauthorized()`, `BadRequest("Укажите корректную дату начала, период от 1 до 8 недель и неотрицательный номер варианта.")`, `BadRequest("Для разгрузки в конце выберите период от двух недель.")`, `BadRequest("Выберите доступную схему тренировок.")`, `Conflict(ex.Message)`.
- **Результат.** `Ok(await generation.PreviewAsync(userId, startDate!.Value, ct, weeks, variant, deload, scheme))`. В коде видны статусы 200, 400, 401, 409.

<a id="s109"></a>

#### S109 — Формирование и сохранение тренировочной программы

**Урок 6.3** · высокая · 3 ч на весь урок. **Входные знания.** Уроки 6.1–6.2, SHA-256 и транзакции.

- **Вызов.** `POST /api/workout-generation` · `WorkoutGenerationController.Generate` · [исходник](../FitGy/Controllers/WorkoutController/WorkoutGenerationController.cs#L30) · доступ: вход.
- **Вход.** `GenerateRequest request`.
- **Именованные контракты.** [GenerateRequest](../FitGy/DTOs/Workout/WorkoutGenerationDtos.cs#L5), [GenerateResult](../FitGy/Services/WorkoutService/WorkoutGenerationService.cs#L27), [PreviewResponse](../FitGy/Services/WorkoutService/WorkoutGenerationService.cs#L23), [Candidate](../FitGy/Services/WorkoutService/ExerciseSelectionService.cs#L15).
- **Последовательность.** Под блокировкой владельца пересчитывает план, сверяет токен и даты, сохраняет агрегат программы в транзакции.
- **Связанные вызовы.** [WorkoutSchedulingService.IsValidStartDate](../FitGy/Services/WorkoutService/WorkoutSchedulingService.cs#L10), [WorkoutGenerationService.SupportsScheme](../FitGy/Services/WorkoutService/WorkoutGenerationService.cs#L29), [WorkoutGenerationService.GenerateAsync](../FitGy/Services/WorkoutService/WorkoutGenerationService.cs#L60), [WorkoutProgramPeriod.LockAsync](../FitGy/Services/WorkoutService/WorkoutProgramPeriod.cs#L10), [WorkoutGenerationService.PreviewAsync](../FitGy/Services/WorkoutService/WorkoutGenerationService.cs#L32), [WorkoutProgressionRules.SupportsGoal](../FitGy/Services/WorkoutService/WorkoutProgressionRules.cs#L9), [ExerciseSelectionService.Level](../FitGy/Services/WorkoutService/ExerciseSelectionService.cs#L18), [ExerciseSelectionService.Normalize](../FitGy/Services/WorkoutService/ExerciseSelectionService.cs#L26), [WorkoutSchedulingService.Schedule](../FitGy/Services/WorkoutService/WorkoutSchedulingService.cs#L29), [WorkoutSchedulingService.IsoDayOfWeek](../FitGy/Services/WorkoutService/WorkoutSchedulingService.cs#L20), [ExerciseSelectionService.GetCandidatesAsync](../FitGy/Services/WorkoutService/ExerciseSelectionService.cs#L47), [ExerciseSelectionService.ReadExclusions](../FitGy/Services/WorkoutService/ExerciseSelectionService.cs#L28), [ExerciseSelectionService.HasEquipment](../FitGy/Services/WorkoutService/ExerciseSelectionService.cs#L44), [ExerciseSelectionService.NeedsBench](../FitGy/Services/WorkoutService/ExerciseSelectionService.cs#L131), [ExerciseSelectionService.GetGroups](../FitGy/Services/WorkoutService/ExerciseSelectionService.cs#L118), [ExerciseSelectionService.Classify](../FitGy/Services/WorkoutService/ExerciseSelectionService.cs#L136), [ExerciseSelectionService.CanonicalName](../FitGy/Services/WorkoutService/ExerciseSelectionService.cs#L105), [WorkoutPlanBuilder.Build](../FitGy/Services/WorkoutService/WorkoutPlanBuilder.cs#L18), [WorkoutPlanBuilder.BuildScheme](../FitGy/Services/WorkoutService/WorkoutPlanBuilder.cs#L79), [WorkoutPlanBuilder.SelectExercises](../FitGy/Services/WorkoutService/WorkoutPlanBuilder.cs#L176), [WorkoutPlanBuilder.Title](../FitGy/Services/WorkoutService/WorkoutPlanBuilder.cs#L143), [WorkoutPlanBuilder.Warnings](../FitGy/Services/WorkoutService/WorkoutPlanBuilder.cs#L240), [WorkoutPlanBuilder.Next](../FitGy/Services/WorkoutService/WorkoutPlanBuilder.cs#L141), [WorkoutPlanBuilder.Exercise](../FitGy/Services/WorkoutService/WorkoutPlanBuilder.cs#L223), [WorkoutPlanBuilder.WarmupMinutes](../FitGy/Services/WorkoutService/WorkoutPlanBuilder.cs#L234), [WorkoutPlanBuilder.EstimateSeconds](../FitGy/Services/WorkoutService/WorkoutPlanBuilder.cs#L231), [WorkoutPlanBuilder.WarmupText](../FitGy/Services/WorkoutService/WorkoutPlanBuilder.cs#L236), [WorkoutPlanBuilder.CountVolume](../FitGy/Services/WorkoutService/WorkoutPlanBuilder.cs#L261), [WorkoutProgramPeriod.IsOccupiedAsync](../FitGy/Services/WorkoutService/WorkoutProgramPeriod.cs#L13).
- **Методы контроллера.** `Valid`.
- **Таблицы и поля.** `WorkoutPrograms` (`WorkoutProgram` · `Id`, `UserId`, `Name`, `Goal`, `StartDate`, `EndDate`, `WorkoutsPerWeek`, `Status`, `IsArchived`), `Workouts` (`Workout` · `Id`, `Title`, `IsRecovery`, `Date`, `DurationMinutes`, `SequenceNumber`, `Status`, `WorkoutProgramId`), `PlanWorkouts` (`PlanWorkout` · `Id`, `Sets`, `Repetitions`, `RepetitionsMax`, `RepsInReserve`, `Weight`, `Order`, `RestSeconds`, `IsWarmup`, `Notes`, `WorkoutId`), `TrainingSettings` (`TrainingSettings` · `UserId`, `Goal`, `FitnessLevel`, `DaysPerWeek`, `SessionDurationMinutes`, `TrainingDays`, `EquipmentIds`, `Restrictions`), `Equipment` (`Equipment` · `Id`, `Name`, `Type`), `Exercises` (`Exercise` · `Id`, `Name`, `DifficultyLevel`, `Status`, `IsBodyweight`), `ExerciseEquipments` (`ExerciseEquipment` · `ExerciseId`, `EquipmentId`), `ExerciseMuscles` (`ExerciseMuscle` · `ExerciseId`, `MuscleId`, `IsPrimary`), `Muscles` (`Muscle` · `Id`, `Name`, `MuscleGroupId`), `MuscleGroups` (`MuscleGroup` · `Id`, `Name`).
- **Операции LINQ, EF и сохранения.** `BeginTransactionAsync`, `Add`, `SaveChangesAsync`, `Select`, `Where`, `AddRange`, `CommitAsync`, `ExecuteSqlInterpolatedAsync`, `SingleOrDefaultAsync`, `AsNoTracking`, `Any`, `Count`, `Distinct`, `ToHashSet`, `Contains`, `ToListAsync`, `OrderBy`, `ToLookup`, `Take`, `Sum`, `AnyAsync`.
- **Явные ветки проверки.** `Unauthorized()`, `BadRequest("Укажите корректную дату начала, период от 1 до 8 недель и неотрицательный номер варианта.")`, `BadRequest("Для разгрузки в конце выберите период от двух недель.")`, `BadRequest("Выберите доступную схему тренировок.")`, `BadRequest("Обновите предварительный просмотр перед сохранением.")`, `Conflict(ex.Message)`.
- **Результат.** `Created($"/api/workout-programs/{result.ProgramId}", result)`. В коде видны статусы 201, 400, 401, 409.

<a id="s110"></a>

#### S110 — Карточка тренировки с планом и статусом редактирования

**Урок 6.4** · высокая · 5 ч на весь урок. **Входные знания.** Уроки 5.4 и 6.1, хранимые статусы.

- **Вызов.** `GET /api/workout-editing/workouts/{workoutId:int}` · `WorkoutEditingController.Card` · [исходник](../FitGy/Controllers/WorkoutController/WorkoutEditingController.cs#L26) · доступ: вход.
- **Вход.** `int workoutId`.
- **Последовательность.** Применяет входные фильтры и правила видимости, затем материализует ответ. Точный состав проекции и сортировки разобран в указанном уроке.
- **Методы контроллера.** `Handle`.
- **Хранение.** Запрос к PostgreSQL напрямую в извлечённой цепочке отсутствует. 
- **Явные ветки проверки.** `Unauthorized()`, `StatusCode(ex.StatusCode, new { error = ex.Message })`.
- **Результат.** HTTP 200 с результатом из действия контроллера. В коде видны статусы 200, 401.

<a id="s111"></a>

#### S111 — Ранжированные альтернативы упражнения

**Урок 6.4** · высокая · 5 ч на весь урок. **Входные знания.** Уроки 5.4 и 6.1, хранимые статусы.

- **Вызов.** `GET /api/workout-editing/workouts/{workoutId:int}/exercises/{planId:int}/alternatives` · `WorkoutEditingController.Alternatives` · [исходник](../FitGy/Controllers/WorkoutController/WorkoutEditingController.cs#L30) · доступ: вход.
- **Вход.** `int workoutId`, `int planId`, `int limit = 20`.
- **Последовательность.** Применяет входные фильтры и правила видимости, затем материализует ответ. Точный состав проекции и сортировки разобран в указанном уроке.
- **Методы контроллера.** `Handle`.
- **Хранение.** Запрос к PostgreSQL напрямую в извлечённой цепочке отсутствует. 
- **Явные ветки проверки.** `Unauthorized()`, `StatusCode(ex.StatusCode, new { error = ex.Message })`.
- **Результат.** HTTP 200 с результатом из действия контроллера. В коде видны статусы 200, 401.

<a id="s112"></a>

#### S112 — Замена упражнения до старта

**Урок 6.4** · высокая · 5 ч на весь урок. **Входные знания.** Уроки 5.4 и 6.1, хранимые статусы.

- **Вызов.** `PUT /api/workout-editing/workouts/{workoutId:int}/exercises/{planId:int}/replace` · `WorkoutEditingController.Replace` · [исходник](../FitGy/Controllers/WorkoutController/WorkoutEditingController.cs#L35) · доступ: вход.
- **Вход.** `int workoutId`, `int planId`, `WorkoutEditingService.ChangeExerciseRequest request`.
- **Именованные контракты.** [ChangeExerciseRequest](../FitGy/Services/WorkoutService/WorkoutEditingService.cs#L17).
- **Последовательность.** Проверяет условия вызова, выполняет операции из списка ниже и формирует ответ. Правила перехода и граничные случаи разобраны в уроке.
- **Методы контроллера.** `Handle`.
- **Хранение.** Запрос к PostgreSQL напрямую в извлечённой цепочке отсутствует. 
- **Явные ветки проверки.** `Unauthorized()`, `StatusCode(ex.StatusCode, new { error = ex.Message })`.
- **Результат.** HTTP 200 с результатом из действия контроллера. В коде видны статусы 200, 401.

<a id="s113"></a>

#### S113 — Добавление упражнения в тренировку

**Урок 6.4** · высокая · 5 ч на весь урок. **Входные знания.** Уроки 5.4 и 6.1, хранимые статусы.

- **Вызов.** `POST /api/workout-editing/workouts/{workoutId:int}/exercises` · `WorkoutEditingController.Add` · [исходник](../FitGy/Controllers/WorkoutController/WorkoutEditingController.cs#L40) · доступ: вход.
- **Вход.** `int workoutId`, `WorkoutEditingService.ChangeExerciseRequest request`.
- **Именованные контракты.** [ChangeExerciseRequest](../FitGy/Services/WorkoutService/WorkoutEditingService.cs#L17).
- **Последовательность.** Проверяет условия вызова, выполняет операции из списка ниже и формирует ответ. Правила перехода и граничные случаи разобраны в уроке.
- **Методы контроллера.** `Handle`.
- **Хранение.** Запрос к PostgreSQL напрямую в извлечённой цепочке отсутствует. 
- **Явные ветки проверки.** `Unauthorized()`, `StatusCode(ex.StatusCode, new { error = ex.Message })`.
- **Результат.** HTTP 200 с результатом из действия контроллера. В коде видны статусы 200, 401.

<a id="s114"></a>

#### S114 — Удаление упражнения с сохранением непустого плана

**Урок 6.4** · высокая · 5 ч на весь урок. **Входные знания.** Уроки 5.4 и 6.1, хранимые статусы.

- **Вызов.** `DELETE /api/workout-editing/workouts/{workoutId:int}/exercises/{planId:int}` · `WorkoutEditingController.Remove` · [исходник](../FitGy/Controllers/WorkoutController/WorkoutEditingController.cs#L44) · доступ: вход.
- **Вход.** `int workoutId`, `int planId`.
- **Последовательность.** Проверяет существование и допустимость удаления с учётом владельца, состояния и связей, затем удаляет запись.
- **Методы контроллера.** `Handle`.
- **Хранение.** Запрос к PostgreSQL напрямую в извлечённой цепочке отсутствует. 
- **Явные ветки проверки.** `Unauthorized()`, `StatusCode(ex.StatusCode, new { error = ex.Message })`.
- **Результат.** HTTP 200 с результатом из действия контроллера. В коде видны статусы 200, 401.

<a id="s115"></a>

#### S115 — Переупорядочивание упражнений

**Урок 6.4** · высокая · 5 ч на весь урок. **Входные знания.** Уроки 5.4 и 6.1, хранимые статусы.

- **Вызов.** `PUT /api/workout-editing/workouts/{workoutId:int}/exercises/order` · `WorkoutEditingController.Reorder` · [исходник](../FitGy/Controllers/WorkoutController/WorkoutEditingController.cs#L48) · доступ: вход.
- **Вход.** `int workoutId`, `WorkoutEditingService.ExerciseOrderRequest request`.
- **Именованные контракты.** [ExerciseOrderRequest](../FitGy/Services/WorkoutService/WorkoutEditingService.cs#L18).
- **Последовательность.** Проверяет условия вызова, выполняет операции из списка ниже и формирует ответ. Правила перехода и граничные случаи разобраны в уроке.
- **Методы контроллера.** `Handle`.
- **Хранение.** Запрос к PostgreSQL напрямую в извлечённой цепочке отсутствует. 
- **Явные ветки проверки.** `Unauthorized()`, `StatusCode(ex.StatusCode, new { error = ex.Message })`.
- **Результат.** HTTP 200 с результатом из действия контроллера. В коде видны статусы 200, 401.

<a id="s116"></a>

#### S116 — Правка предписанной нагрузки

**Урок 6.4** · высокая · 5 ч на весь урок. **Входные знания.** Уроки 5.4 и 6.1, хранимые статусы.

- **Вызов.** `PUT /api/workout-editing/workouts/{workoutId:int}/exercises/{planId:int}/load` · `WorkoutEditingController.Load` · [исходник](../FitGy/Controllers/WorkoutController/WorkoutEditingController.cs#L52) · доступ: вход.
- **Вход.** `int workoutId`, `int planId`, `WorkoutEditingService.ChangeLoadRequest request`.
- **Именованные контракты.** [ChangeLoadRequest](../FitGy/Services/WorkoutService/WorkoutEditingService.cs#L20).
- **Последовательность.** Проверяет условия вызова, выполняет операции из списка ниже и формирует ответ. Правила перехода и граничные случаи разобраны в уроке.
- **Методы контроллера.** `Handle`.
- **Хранение.** Запрос к PostgreSQL напрямую в извлечённой цепочке отсутствует. 
- **Явные ветки проверки.** `Unauthorized()`, `StatusCode(ex.StatusCode, new { error = ex.Message })`.
- **Результат.** HTTP 200 с результатом из действия контроллера. В коде видны статусы 200, 401.

<a id="s117"></a>

#### S117 — Перенос на дату внутри программы

**Урок 6.4** · высокая · 5 ч на весь урок. **Входные знания.** Уроки 5.4 и 6.1, хранимые статусы.

- **Вызов.** `PUT /api/workout-editing/workouts/{workoutId:int}/reschedule` · `WorkoutEditingController.Reschedule` · [исходник](../FitGy/Controllers/WorkoutController/WorkoutEditingController.cs#L57) · доступ: вход.
- **Вход.** `int workoutId`, `WorkoutEditingService.RescheduleRequest request`.
- **Именованные контракты.** [RescheduleRequest](../FitGy/Services/WorkoutService/WorkoutEditingService.cs#L22).
- **Последовательность.** Проверяет условия вызова, выполняет операции из списка ниже и формирует ответ. Правила перехода и граничные случаи разобраны в уроке.
- **Методы контроллера.** `Handle`.
- **Хранение.** Запрос к PostgreSQL напрямую в извлечённой цепочке отсутствует. 
- **Явные ветки проверки.** `Unauthorized()`, `StatusCode(ex.StatusCode, new { error = ex.Message })`.
- **Результат.** HTTP 200 с результатом из действия контроллера. В коде видны статусы 200, 401.

<a id="s118"></a>

#### S118 — Ручная отметка пропуска

**Урок 6.4** · высокая · 5 ч на весь урок. **Входные знания.** Уроки 5.4 и 6.1, хранимые статусы.

- **Вызов.** `PUT /api/workout-editing/workouts/{workoutId:int}/skipped` · `WorkoutEditingController.SetSkipped` · [исходник](../FitGy/Controllers/WorkoutController/WorkoutEditingController.cs#L62) · доступ: вход.
- **Вход.** `int workoutId`, `WorkoutEditingService.SkipRequest request`.
- **Именованные контракты.** [SkipRequest](../FitGy/Services/WorkoutService/WorkoutEditingService.cs#L23).
- **Последовательность.** Проверяет условия вызова, выполняет операции из списка ниже и формирует ответ. Правила перехода и граничные случаи разобраны в уроке.
- **Методы контроллера.** `Handle`.
- **Хранение.** Запрос к PostgreSQL напрямую в извлечённой цепочке отсутствует. 
- **Явные ветки проверки.** `Unauthorized()`, `StatusCode(ex.StatusCode, new { error = ex.Message })`.
- **Результат.** HTTP 200 с результатом из действия контроллера. В коде видны статусы 200, 401.

<a id="s119"></a>

#### S119 — Пропущенные тренировки и возможные даты

**Урок 6.4** · высокая · 5 ч на весь урок. **Входные знания.** Уроки 5.4 и 6.1, хранимые статусы.

- **Вызов.** `GET /api/workout-guidance/missed` · `WorkoutGuidanceController.Missed` · [исходник](../FitGy/Controllers/WorkoutController/WorkoutGuidanceController.cs#L35) · доступ: вход.
- **Вход.** `DateOnly? asOf`.
- **Именованные контракты.** [MissedWorkout](../FitGy/Services/WorkoutService/WorkoutRecoveryService.cs#L8).
- **Последовательность.** Ищет просроченные и явно пропущенные занятия без истории и предлагает свободные даты.
- **Связанные вызовы.** [WorkoutRecoveryService.GetMissedAsync](../FitGy/Services/WorkoutService/WorkoutRecoveryService.cs#L11).
- **Таблицы и поля.** `Workouts` (`Workout` · `Id`, `Date`, `Status`, `WorkoutProgramId`), `WorkoutPrograms` (`WorkoutProgram` · `Id`, `UserId`, `StartDate`, `EndDate`, `Status`, `IsArchived`), `WorkoutSessions` (`WorkoutSession` · `Id`, `WorkoutId`, `Status`), `WorkoutResults` (`WorkoutResult` · `Id`, `WorkoutId`).
- **Операции LINQ, EF и сохранения.** `ToListAsync`, `AsNoTracking`, `Any`, `ToHashSet`, `Select`, `Where`, `Add`, `Contains`.
- **Явные ветки проверки.** `Unauthorized()`, `BadRequest("Некорректная дата.")`.
- **Результат.** `Ok(await recovery.GetMissedAsync(UserId, date, ct))`. В коде видны статусы 200, 400, 401.

<a id="s120"></a>

#### S120 — Перенос пропущенной тренировки

**Урок 6.4** · высокая · 5 ч на весь урок. **Входные знания.** Уроки 5.4 и 6.1, хранимые статусы.

- **Вызов.** `POST /api/workout-guidance/workouts/{workoutId:int}/recover` · `WorkoutGuidanceController.Recover` · [исходник](../FitGy/Controllers/WorkoutController/WorkoutGuidanceController.cs#L44) · доступ: вход.
- **Вход.** `int workoutId`, `RecoverRequest request`.
- **Именованные контракты.** [RecoverRequest](../FitGy/DTOs/Workout/WorkoutGuidanceDtos.cs#L3), [WorkoutEditingService](../FitGy/Services/WorkoutService/WorkoutEditingService.cs#L7), [WorkoutCard](../FitGy/Services/WorkoutService/WorkoutEditingService.cs#L12), [RescheduleRequest](../FitGy/Services/WorkoutService/WorkoutEditingService.cs#L22), [MissedWorkout](../FitGy/Services/WorkoutService/WorkoutRecoveryService.cs#L8), [EditError](../FitGy/Services/WorkoutService/WorkoutEditingService.cs#L25), [ExerciseCard](../FitGy/Services/WorkoutService/WorkoutEditingService.cs#L9).
- **Последовательность.** Проверяет, что занятие числится пропущенным, и делегирует перенос с проверкой даты.
- **Связанные вызовы.** [WorkoutRecoveryService.RescheduleMissedAsync](../FitGy/Services/WorkoutService/WorkoutRecoveryService.cs#L50), [WorkoutRecoveryService.GetMissedAsync](../FitGy/Services/WorkoutService/WorkoutRecoveryService.cs#L11), [WorkoutEditingService.RescheduleAsync](../FitGy/Services/WorkoutService/WorkoutEditingService.cs#L275), [WorkoutEditingService.Invalid](../FitGy/Services/WorkoutService/WorkoutEditingService.cs#L32), [WorkoutEditingService.LockEditableWorkoutAsync](../FitGy/Services/WorkoutService/WorkoutEditingService.cs#L123), [WorkoutLocks.LockWorkoutAsync](../FitGy/Data/WorkoutLocks.cs#L8), [WorkoutEditingService.HasStartedAsync](../FitGy/Services/WorkoutService/WorkoutEditingService.cs#L131), [WorkoutEditingService.GetCardAsync](../FitGy/Services/WorkoutService/WorkoutEditingService.cs#L46), [FitGyDbContext.WorkoutsForUser](../FitGy/Data/FitGyDbContext.cs#L49).
- **Таблицы и поля.** `Workouts` (`Workout` · `Id`, `Title`, `Date`, `DurationMinutes`, `SequenceNumber`, `Status`, `WorkoutProgramId`), `WorkoutPrograms` (`WorkoutProgram` · `Id`, `UserId`, `Name`, `StartDate`, `EndDate`, `Status`, `IsArchived`), `WorkoutSessions` (`WorkoutSession` · `Id`, `WorkoutId`, `Status`, `CompletionMode`), `WorkoutResults` (`WorkoutResult` · `Id`, `Sets`, `Repetitions`, `Weight`, `WorkoutId`, `ExerciseId`), `PlanWorkouts` (`PlanWorkout` · `Id`, `Sets`, `Repetitions`, `RepetitionsMax`, `RepsInReserve`, `Weight`, `Order`, `RestSeconds`, `IsWarmup`, `Notes`, `WorkoutId`), `Exercises` (`Exercise` · `Id`, `Name`, `ExecutionTechnique`, `Status`), `ExerciseMuscles` (`ExerciseMuscle` · `ExerciseId`, `MuscleId`, `IsPrimary`), `Muscles` (`Muscle` · `Id`, `Name`).
- **Операции LINQ, EF и сохранения.** `FirstOrDefault`, `ToListAsync`, `AsNoTracking`, `Any`, `ToHashSet`, `Select`, `Where`, `Add`, `Contains`, `BeginTransactionAsync`, `FromSqlInterpolated`, `AnyAsync`, `SaveChangesAsync`, `CommitAsync`, `SingleOrDefaultAsync`.
- **Явные ветки проверки.** `Unauthorized()`, `BadRequest("Укажите date.")`, `StatusCode(e.StatusCode, new { error = e.Message })`.
- **Результат.** `Ok(await recovery.RescheduleMissedAsync(UserId, workoutId, request.Date`. В коде видны статусы 200, 400, 401, 409.

<a id="s121"></a>

#### S121 — Список собственных шаблонов

**Урок 6.5** · средняя · 4 ч на весь урок. **Входные знания.** Уроки 5.4 и 6.4, FK и UTC.

- **Вызов.** `GET /api/workout-templates` · `WorkoutTemplatesController.List` · [исходник](../FitGy/Controllers/WorkoutController/WorkoutTemplatesController.cs#L16) · доступ: вход.
- **Вход.** параметров предметной области нет.
- **Последовательность.** Применяет входные фильтры и правила видимости, затем материализует ответ. Точный состав проекции и сортировки разобран в указанном уроке.
- **Связанные вызовы.** [WorkoutTemplateService.ListAsync](../FitGy/Services/WorkoutService/WorkoutTemplateService.cs#L29).
- **Таблицы и поля.** `WorkoutTemplates` (`WorkoutTemplate` · `Id`, `UserId`, `Name`, `Goal`, `CreatedAtUtc`), `WorkoutTemplateExercises` (`WorkoutTemplateExercise` · `Id`, `WorkoutTemplateId`).
- **Операции LINQ, EF и сохранения.** `ToListAsync`, `Select`, `OrderByDescending`, `Where`, `AsNoTracking`, `Count`.
- **Результат.** `UserId is null ? Unauthorized() : Ok(await templates.ListAsync(UserId, ct))`. В коде видны статусы 200, 401.

<a id="s122"></a>

#### S122 — Чтение состава шаблона

**Урок 6.5** · средняя · 4 ч на весь урок. **Входные знания.** Уроки 5.4 и 6.4, FK и UTC.

- **Вызов.** `GET /api/workout-templates/{id:int}` · `WorkoutTemplatesController.Get` · [исходник](../FitGy/Controllers/WorkoutController/WorkoutTemplatesController.cs#L20) · доступ: вход.
- **Вход.** `int id`.
- **Именованные контракты.** [TemplateDetail](../FitGy/Services/WorkoutService/WorkoutTemplateService.cs#L22).
- **Последовательность.** Применяет входные фильтры и правила видимости, затем материализует ответ. Точный состав проекции и сортировки разобран в указанном уроке.
- **Связанные вызовы.** [WorkoutTemplateService.GetAsync](../FitGy/Services/WorkoutService/WorkoutTemplateService.cs#L40).
- **Таблицы и поля.** `WorkoutTemplates` (`WorkoutTemplate` · `Id`, `UserId`, `Name`, `Goal`, `CreatedAtUtc`), `WorkoutTemplateExercises` (`WorkoutTemplateExercise` · `Id`, `WorkoutTemplateId`, `ExerciseId`, `Order`, `Sets`, `Repetitions`, `RepetitionsMax`, `RepsInReserve`, `Weight`, `RestSeconds`, `IsWarmup`), `Exercises` (`Exercise` · `Id`, `Name`).
- **Операции LINQ, EF и сохранения.** `SingleOrDefaultAsync`, `Select`, `Where`, `AsNoTracking`, `ToListAsync`, `ThenBy`, `OrderBy`, `First`.
- **Явные ветки проверки.** `Unauthorized()`.
- **Результат.** `template is null ? NotFound() : Ok(template)`. В коде видны статусы 200, 401, 404.

<a id="s123"></a>

#### S123 — Шаблон из сохранённой тренировки

**Урок 6.5** · средняя · 4 ч на весь урок. **Входные знания.** Уроки 5.4 и 6.4, FK и UTC.

- **Вызов.** `POST /api/workout-templates/from-workout` · `WorkoutTemplatesController.Create` · [исходник](../FitGy/Controllers/WorkoutController/WorkoutTemplatesController.cs#L28) · доступ: вход.
- **Вход.** `WorkoutTemplateService.CreateRequest request`.
- **Именованные контракты.** [CreateRequest](../FitGy/Services/WorkoutService/WorkoutTemplateService.cs#L13), [TemplateDetail](../FitGy/Services/WorkoutService/WorkoutTemplateService.cs#L22), [TemplateException](../FitGy/Services/WorkoutService/WorkoutTemplateService.cs#L9).
- **Последовательность.** Проверяет входные данные и ссылки, создаёт запись с прикладными ограничениями и сохраняет её в EF Core.
- **Связанные вызовы.** [WorkoutTemplateService.CreateAsync](../FitGy/Services/WorkoutService/WorkoutTemplateService.cs#L56), [WorkoutTemplateService.Invalid](../FitGy/Services/WorkoutService/WorkoutTemplateService.cs#L27), [WorkoutLocks.LockWorkoutAsync](../FitGy/Data/WorkoutLocks.cs#L8), [WorkoutTemplateService.GetAsync](../FitGy/Services/WorkoutService/WorkoutTemplateService.cs#L40).
- **Таблицы и поля.** `PlanWorkouts` (`PlanWorkout` · `Id`, `Sets`, `Repetitions`, `RepetitionsMax`, `RepsInReserve`, `Weight`, `Order`, `RestSeconds`, `IsWarmup`, `Notes`, `WorkoutId`), `WorkoutPrograms` (`WorkoutProgram` · `Id`, `UserId`, `Name`, `Goal`, `Status`), `WorkoutTemplates` (`WorkoutTemplate` · `Id`, `UserId`, `Name`, `Goal`, `CreatedAtUtc`), `WorkoutTemplateExercises` (`WorkoutTemplateExercise` · `Id`, `WorkoutTemplateId`, `ExerciseId`, `Order`, `Sets`, `Repetitions`, `RepetitionsMax`, `RepsInReserve`, `Weight`, `RestSeconds`, `IsWarmup`), `Exercises` (`Exercise` · `Id`, `Name`, `Status`), `Workouts` (`Workout` · `Id`, `Status`, `WorkoutProgramId`).
- **Операции LINQ, EF и сохранения.** `BeginTransactionAsync`, `ToListAsync`, `ThenBy`, `OrderBy`, `Where`, `AsNoTracking`, `Count`, `Distinct`, `Select`, `SingleAsync`, `Add`, `SaveChangesAsync`, `AddRange`, `CommitAsync`, `SingleOrDefaultAsync`, `First`.
- **Явные ветки проверки.** `Unauthorized()`, `StatusCode(e.Status, new { error = e.Message })`.
- **Результат.** `Created($"/api/workout-templates/{template.Id}", template)`. В коде видны статусы 201, 400, 401.

<a id="s124"></a>

#### S124 — Замена состава тренировки по шаблону

**Урок 6.5** · средняя · 4 ч на весь урок. **Входные знания.** Уроки 5.4 и 6.4, FK и UTC.

- **Вызов.** `POST /api/workout-templates/{id:int}/apply/{workoutId:int}` · `WorkoutTemplatesController.Apply` · [исходник](../FitGy/Controllers/WorkoutController/WorkoutTemplatesController.cs#L41) · доступ: вход.
- **Вход.** `int id`, `int workoutId`.
- **Последовательность.** Проверяет условия вызова, выполняет операции из списка ниже и формирует ответ. Правила перехода и граничные случаи разобраны в уроке.
- **Связанные вызовы.** [WorkoutTemplateService.ApplyAsync](../FitGy/Services/WorkoutService/WorkoutTemplateService.cs#L135), [WorkoutLocks.LockWorkoutAsync](../FitGy/Data/WorkoutLocks.cs#L8), [WorkoutEditingService.HasStartedAsync](../FitGy/Services/WorkoutService/WorkoutEditingService.cs#L131), [WorkoutTemplateService.GetApplicableItemsAsync](../FitGy/Services/WorkoutService/WorkoutTemplateService.cs#L185), [WorkoutEditingService.ReadMatchingExclusionsAsync](../FitGy/Services/WorkoutService/WorkoutEditingService.cs#L34), [ExerciseSelectionService.ReadExclusions](../FitGy/Services/WorkoutService/ExerciseSelectionService.cs#L28), [ExerciseSelectionService.Normalize](../FitGy/Services/WorkoutService/ExerciseSelectionService.cs#L26), [ExerciseSelectionService.HasEquipment](../FitGy/Services/WorkoutService/ExerciseSelectionService.cs#L44), [WorkoutTemplateService.ToPlan](../FitGy/Services/WorkoutService/WorkoutTemplateService.cs#L219).
- **Таблицы и поля.** `PlanWorkouts` (`PlanWorkout` · `Id`, `Sets`, `Repetitions`, `RepetitionsMax`, `RepsInReserve`, `Weight`, `Order`, `RestSeconds`, `IsWarmup`, `Notes`, `WorkoutId`), `WorkoutSessions` (`WorkoutSession` · `Id`, `WorkoutId`, `Status`), `WorkoutResults` (`WorkoutResult` · `Id`, `Sets`, `Repetitions`, `Weight`, `WorkoutId`, `ExerciseId`), `WorkoutTemplates` (`WorkoutTemplate` · `Id`, `UserId`, `Name`), `WorkoutTemplateExercises` (`WorkoutTemplateExercise` · `Id`, `WorkoutTemplateId`, `ExerciseId`, `Order`, `Sets`, `Repetitions`, `RepetitionsMax`, `RepsInReserve`, `Weight`, `RestSeconds`, `IsWarmup`), `TrainingSettings` (`TrainingSettings` · `UserId`, `EquipmentIds`, `Restrictions`), `Exercises` (`Exercise` · `Id`, `Name`, `Status`, `IsBodyweight`), `ExerciseEquipments` (`ExerciseEquipment` · `ExerciseId`, `EquipmentId`), `Workouts` (`Workout` · `Id`, `Status`), `WorkoutPrograms` (`WorkoutProgram` · `Id`, `UserId`, `Name`, `Status`).
- **Операции LINQ, EF и сохранения.** `BeginTransactionAsync`, `ToListAsync`, `Where`, `RemoveRange`, `SaveChangesAsync`, `AddRange`, `CommitAsync`, `AnyAsync`, `ToArrayAsync`, `ThenBy`, `OrderBy`, `AsNoTracking`, `Count`, `Distinct`, `Select`, `SingleOrDefaultAsync`, `ToHashSet`, `Contains`, `Any`.
- **Явные ветки проверки.** `Unauthorized()`, `StatusCode(e.Status, new { error = e.Message })`.
- **Результат.** ID шаблона и тренировки, число упражнений. В коде видны статусы 200, 401.

<a id="s125"></a>

#### S125 — Шаблон с заданными упражнениями

**Урок 6.5** · средняя · 4 ч на весь урок. **Входные знания.** Уроки 5.4 и 6.4, FK и UTC.

- **Вызов.** `POST /api/workout-templates` · `WorkoutTemplatesController.CreateCustom` · [исходник](../FitGy/Controllers/WorkoutController/WorkoutTemplatesController.cs#L50) · доступ: вход.
- **Вход.** `WorkoutTemplateService.CustomRequest request`.
- **Именованные контракты.** [CustomRequest](../FitGy/Services/WorkoutService/WorkoutTemplateService.cs#L16), [TemplateDetail](../FitGy/Services/WorkoutService/WorkoutTemplateService.cs#L22), [TemplateException](../FitGy/Services/WorkoutService/WorkoutTemplateService.cs#L9).
- **Последовательность.** Проверяет входные данные и ссылки, создаёт запись с прикладными ограничениями и сохраняет её в EF Core.
- **Связанные вызовы.** [WorkoutTemplateService.CreateCustomAsync](../FitGy/Services/WorkoutService/WorkoutTemplateService.cs#L98), [WorkoutTemplateService.Invalid](../FitGy/Services/WorkoutService/WorkoutTemplateService.cs#L27).
- **Таблицы и поля.** `Exercises` (`Exercise` · `Id`, `Name`, `Status`), `WorkoutTemplates` (`WorkoutTemplate` · `Id`, `UserId`, `Name`, `Goal`, `CreatedAtUtc`), `WorkoutTemplateExercises` (`WorkoutTemplateExercise` · `Id`, `WorkoutTemplateId`, `ExerciseId`, `Order`, `Sets`, `Repetitions`, `Weight`, `RestSeconds`, `IsWarmup`, `Notes`).
- **Операции LINQ, EF и сохранения.** `Any`, `Select`, `Count`, `Distinct`, `ToDictionaryAsync`, `Where`, `AsNoTracking`, `Contains`, `BeginTransactionAsync`, `Add`, `SaveChangesAsync`, `AddRange`, `CommitAsync`.
- **Явные ветки проверки.** `Unauthorized()`, `StatusCode(e.Status, new { error = e.Message })`.
- **Результат.** `CreatedAtAction(nameof(Get), new { id = template.Id }, template)`. В коде видны статусы 201, 400, 401.

<a id="s126"></a>

#### S126 — Удаление шаблона

**Урок 6.5** · средняя · 4 ч на весь урок. **Входные знания.** Уроки 5.4 и 6.4, FK и UTC.

- **Вызов.** `DELETE /api/workout-templates/{id:int}` · `WorkoutTemplatesController.Delete` · [исходник](../FitGy/Controllers/WorkoutController/WorkoutTemplatesController.cs#L63) · доступ: вход.
- **Вход.** `int id`.
- **Последовательность.** Проверяет существование и допустимость удаления с учётом владельца, состояния и связей, затем удаляет запись.
- **Связанные вызовы.** [WorkoutTemplateService.DeleteAsync](../FitGy/Services/WorkoutService/WorkoutTemplateService.cs#L88).
- **Таблицы и поля.** `WorkoutTemplates` (`WorkoutTemplate` · `Id`, `UserId`).
- **Операции LINQ, EF и сохранения.** `BeginTransactionAsync`, `SingleOrDefaultAsync`, `Remove`, `SaveChangesAsync`, `CommitAsync`.
- **Явные ветки проверки.** `Unauthorized()`, `StatusCode(e.Status, new { error = e.Message })`.
- **Результат.** `NoContent()`. В коде видны статусы 204, 401.

<a id="s127"></a>

#### S127 — Назначение новой тренировки по шаблону

**Урок 6.5** · средняя · 4 ч на весь урок. **Входные знания.** Уроки 5.4 и 6.4, FK и UTC.

- **Вызов.** `POST /api/workout-templates/{id:int}/schedule` · `WorkoutTemplatesController.Schedule` · [исходник](../FitGy/Controllers/WorkoutController/WorkoutTemplatesController.cs#L72) · доступ: вход.
- **Вход.** `int id`, `WorkoutTemplateService.ScheduleRequest request`.
- **Именованные контракты.** [ScheduleRequest](../FitGy/Services/WorkoutService/WorkoutTemplateService.cs#L17), [ScheduledWorkout](../FitGy/Services/WorkoutService/WorkoutTemplateService.cs#L18), [TemplateException](../FitGy/Services/WorkoutService/WorkoutTemplateService.cs#L9).
- **Последовательность.** Проверяет условия вызова, выполняет операции из списка ниже и формирует ответ. Правила перехода и граничные случаи разобраны в уроке.
- **Связанные вызовы.** [WorkoutTemplateService.ScheduleAsync](../FitGy/Services/WorkoutService/WorkoutTemplateService.cs#L151), [WorkoutTemplateService.Invalid](../FitGy/Services/WorkoutService/WorkoutTemplateService.cs#L27), [WorkoutTemplateService.GetApplicableItemsAsync](../FitGy/Services/WorkoutService/WorkoutTemplateService.cs#L185), [WorkoutEditingService.ReadMatchingExclusionsAsync](../FitGy/Services/WorkoutService/WorkoutEditingService.cs#L34), [ExerciseSelectionService.ReadExclusions](../FitGy/Services/WorkoutService/ExerciseSelectionService.cs#L28), [ExerciseSelectionService.Normalize](../FitGy/Services/WorkoutService/ExerciseSelectionService.cs#L26), [ExerciseSelectionService.HasEquipment](../FitGy/Services/WorkoutService/ExerciseSelectionService.cs#L44), [WorkoutTemplateService.ToPlan](../FitGy/Services/WorkoutService/WorkoutTemplateService.cs#L219).
- **Таблицы и поля.** `WorkoutPrograms` (`WorkoutProgram` · `Id`, `UserId`, `Name`, `StartDate`, `EndDate`, `Status`, `IsArchived`), `Workouts` (`Workout` · `Id`, `Date`, `DurationMinutes`, `SequenceNumber`, `Status`, `WorkoutProgramId`), `PlanWorkouts` (`PlanWorkout` · `Id`, `Sets`, `Repetitions`, `RepetitionsMax`, `RepsInReserve`, `Weight`, `Order`, `RestSeconds`, `IsWarmup`, `Notes`, `WorkoutId`), `WorkoutTemplates` (`WorkoutTemplate` · `Id`, `UserId`, `Name`), `WorkoutTemplateExercises` (`WorkoutTemplateExercise` · `Id`, `WorkoutTemplateId`, `ExerciseId`, `Order`, `Sets`, `Repetitions`, `RepetitionsMax`, `RepsInReserve`, `Weight`, `RestSeconds`, `IsWarmup`), `TrainingSettings` (`TrainingSettings` · `UserId`, `EquipmentIds`, `Restrictions`), `Exercises` (`Exercise` · `Id`, `Name`, `Status`, `IsBodyweight`), `ExerciseEquipments` (`ExerciseEquipment` · `ExerciseId`, `EquipmentId`).
- **Операции LINQ, EF и сохранения.** `BeginTransactionAsync`, `ToListAsync`, `AsNoTracking`, `FromSqlInterpolated`, `Where`, `AnyAsync`, `MaxAsync`, `Add`, `SaveChangesAsync`, `AddRange`, `CommitAsync`, `ToArrayAsync`, `ThenBy`, `OrderBy`, `Count`, `Distinct`, `Select`, `SingleOrDefaultAsync`, `ToHashSet`, `Contains`, `Any`.
- **Явные ветки проверки.** `Unauthorized()`, `StatusCode(e.Status, new { error = e.Message })`.
- **Результат.** ID созданной тренировки и программы. В коде видны статусы 201, 400, 401.

<a id="s128"></a>

#### S128 — Агрегирование завершённых подходов в результат

**Урок 7.1** · высокая · 4 ч на весь урок. **Входные знания.** Уроки 5.4 и 6.4, уникальные индексы и блокировки.

- **Точка входа.** [FitGy/Models/Workout/WorkoutResult.cs](../FitGy/Models/Workout/WorkoutResult.cs) · `UpdateTotals из пакетной записи и UpsertSet` · внутренний запуск.
- **Разбор.** Алгоритм, данные, проверки, практический пример и вопросы приведены в уроке 7.1.

<a id="s129"></a>

#### S129 — Чтение результатов тренировок

**Урок 7.1** · высокая · 4 ч на весь урок. **Входные знания.** Уроки 5.4 и 6.4, уникальные индексы и блокировки.

- **Вызов.** `GET /api/workout-results` · `WorkoutResultsController.GetWorkoutResults` · [исходник](../FitGy/Controllers/WorkoutController/WorkoutResultsController.cs#L54) · доступ: вход.
- **Вход.** параметров предметной области нет.
- **Именованные контракты.** [WorkoutResultResponse](../FitGy/DTOs/Workout/WorkoutResultsDtos.cs#L3).
- **Последовательность.** Применяет входные фильтры и правила видимости, затем материализует ответ. Точный состав проекции и сортировки разобран в указанном уроке.
- **Методы контроллера.** `UserWorkoutResults`, `Project`.
- **Таблицы и поля.** `WorkoutResults` (`WorkoutResult` · `Id`, `Sets`, `Repetitions`, `Weight`, `DurationSeconds`, `WorkoutId`, `ExerciseId`, `WorkoutSessionId`), `Workouts` (`Workout` · `Id`, `WorkoutProgramId`), `WorkoutPrograms` (`WorkoutProgram` · `Id`, `UserId`).
- **Операции LINQ, EF и сохранения.** `ThenBy`, `OrderBy`, `AsNoTracking`, `ToListAsync`, `Where`, `Any`, `Select`.
- **Явные ветки проверки.** `Unauthorized()`.
- **Результат.** `Ok(results)`. В коде видны статусы 200, 401.

<a id="s130"></a>

#### S130 — Чтение результата тренировки

**Урок 7.1** · высокая · 4 ч на весь урок. **Входные знания.** Уроки 5.4 и 6.4, уникальные индексы и блокировки.

- **Вызов.** `GET /api/workout-results/{id:int}` · `WorkoutResultsController.GetWorkoutResultById` · [исходник](../FitGy/Controllers/WorkoutController/WorkoutResultsController.cs#L72) · доступ: вход.
- **Вход.** `int id`.
- **Именованные контракты.** [WorkoutResultResponse](../FitGy/DTOs/Workout/WorkoutResultsDtos.cs#L3).
- **Последовательность.** Сужает выборку до указанного ID, проверяет отсутствие записи и возвращает её проекцию.
- **Методы контроллера.** `UserWorkoutResults`, `Project`.
- **Таблицы и поля.** `WorkoutResults` (`WorkoutResult` · `Id`, `Sets`, `Repetitions`, `Weight`, `DurationSeconds`, `WorkoutId`, `ExerciseId`, `WorkoutSessionId`), `Workouts` (`Workout` · `Id`, `WorkoutProgramId`), `WorkoutPrograms` (`WorkoutProgram` · `Id`, `UserId`).
- **Операции LINQ, EF и сохранения.** `Where`, `AsNoTracking`, `FirstOrDefaultAsync`, `Any`, `Select`.
- **Явные ветки проверки.** `Unauthorized()`, `NotFound( "Результат тренировки не найден.")`.
- **Результат.** `Ok(result)`. В коде видны статусы 200, 401, 404.

<a id="s131"></a>

#### S131 — Запуск обычной тренировочной сессии

**Урок 7.1** · высокая · 4 ч на весь урок. **Входные знания.** Уроки 5.4 и 6.4, уникальные индексы и блокировки.

- **Вызов.** `POST /api/workout-sessions/start` · `WorkoutSessionsController.StartWorkout` · [исходник](../FitGy/Controllers/WorkoutController/WorkoutSessionsController.cs#L100) · доступ: вход.
- **Вход.** `StartWorkoutRequest request`.
- **Именованные контракты.** [StartWorkoutRequest](../FitGy/DTOs/Workout/WorkoutSessionsDtos.cs#L3), [WorkoutSessionResponse](../FitGy/DTOs/Workout/WorkoutSessionsDtos.cs#L5).
- **Последовательность.** Проверяет собственную тренировку под строковой блокировкой, затем наличие сессии. Для существующей сессии возвращает 409.
- **Связанные вызовы.** [WorkoutLocks.LockWorkoutAsync](../FitGy/Data/WorkoutLocks.cs#L8).
- **Методы контроллера.** `ToResponse`.
- **Таблицы и поля.** `WorkoutSessions` (`WorkoutSession` · `Id`, `WorkoutId`, `StartedAtUtc`, `CompletedAtUtc`, `Status`, `CompletionMode`), `Workouts` (`Workout` · `Id`, `Status`), `WorkoutPrograms` (`WorkoutProgram` · `Id`, `Status`).
- **Операции LINQ, EF и сохранения.** `BeginTransactionAsync`, `FirstOrDefaultAsync`, `AsNoTracking`, `Add`, `SaveChangesAsync`, `CommitAsync`.
- **Явные ветки проверки.** `Unauthorized()`, `BadRequest("Некорректная тренировка.")`, `NotFound("Тренировка не найдена.")`, `Conflict("Сессия этой тренировки уже существует.")`.
- **Результат.** `Ok(ToResponse(session))`. В коде видны статусы 200, 400, 401, 404, 409.

<a id="s132"></a>

#### S132 — Чтение сессии с результатами и подходами

**Урок 7.1** · высокая · 4 ч на весь урок. **Входные знания.** Уроки 5.4 и 6.4, уникальные индексы и блокировки.

- **Вызов.** `GET /api/workout-sessions/{id:int}` · `WorkoutSessionsController.GetSession` · [исходник](../FitGy/Controllers/WorkoutController/WorkoutSessionsController.cs#L159) · доступ: вход.
- **Вход.** `int id`.
- **Последовательность.** Применяет входные фильтры и правила видимости, затем материализует ответ. Точный состав проекции и сортировки разобран в указанном уроке.
- **Таблицы и поля.** `WorkoutSessions` (`WorkoutSession` · `Id`, `WorkoutId`, `StartedAtUtc`, `CompletedAtUtc`, `Status`, `CompletionMode`), `Workouts` (`Workout` · `Id`, `Status`, `WorkoutProgramId`), `WorkoutPrograms` (`WorkoutProgram` · `Id`, `UserId`, `Status`), `WorkoutResults` (`WorkoutResult` · `Id`, `Sets`, `Repetitions`, `Weight`, `DurationSeconds`, `WorkoutId`, `ExerciseId`, `WorkoutSessionId`), `WorkoutSets` (`WorkoutSet` · `Id`, `WorkoutResultId`, `SetNumber`, `Repetitions`, `Weight`, `DurationSeconds`, `IsCompleted`).
- **Операции LINQ, EF и сохранения.** `FirstOrDefaultAsync`, `Select`, `Where`, `AsNoTracking`, `Any`, `ToListAsync`, `OrderBy`, `ThenBy`, `Contains`.
- **Явные ветки проверки.** `Unauthorized()`, `NotFound("Сессия не найдена.")`.
- **Результат.** HTTP 200 с результатом из действия контроллера. В коде видны статусы 200, 401, 404.

<a id="s133"></a>

#### S133 — Чтение статуса сессии по тренировке

**Урок 7.1** · высокая · 4 ч на весь урок. **Входные знания.** Уроки 5.4 и 6.4, уникальные индексы и блокировки.

- **Вызов.** `GET /api/workout-sessions/workout/{workoutId:int}` · `WorkoutSessionsController.GetSessionByWorkout` · [исходник](../FitGy/Controllers/WorkoutController/WorkoutSessionsController.cs#L239) · доступ: вход.
- **Вход.** `int workoutId`.
- **Именованные контракты.** [WorkoutSessionResponse](../FitGy/DTOs/Workout/WorkoutSessionsDtos.cs#L5).
- **Последовательность.** Применяет входные фильтры и правила видимости, затем материализует ответ. Точный состав проекции и сортировки разобран в указанном уроке.
- **Методы контроллера.** `ToResponse`.
- **Таблицы и поля.** `Workouts` (`Workout` · `Id`, `Status`, `WorkoutProgramId`), `WorkoutPrograms` (`WorkoutProgram` · `Id`, `UserId`, `Status`), `WorkoutSessions` (`WorkoutSession` · `Id`, `WorkoutId`, `StartedAtUtc`, `CompletedAtUtc`, `Status`, `CompletionMode`).
- **Операции LINQ, EF и сохранения.** `AnyAsync`, `AsNoTracking`, `Any`, `FirstOrDefaultAsync`.
- **Явные ветки проверки.** `Unauthorized()`, `NotFound("Тренировка не найдена.")`.
- **Результат.** `Ok(ToResponse(session))`. В коде видны статусы 200, 401, 404.

<a id="s134"></a>

#### S134 — Пакетное создание результата и подходов

**Урок 7.1** · высокая · 4 ч на весь урок. **Входные знания.** Уроки 5.4 и 6.4, уникальные индексы и блокировки.

- **Вызов.** `POST /api/workout-sessions/{id:int}/results` · `WorkoutSessionsController.CreateExerciseResult` · [исходник](../FitGy/Controllers/WorkoutController/WorkoutSessionsController.cs#L274) · доступ: вход.
- **Вход.** `int id`, `SaveExerciseResultRequest request`.
- **Именованные контракты.** [SaveExerciseResultRequest](../FitGy/DTOs/Workout/WorkoutSessionsDtos.cs#L23), [SaveWorkoutSetRequest](../FitGy/DTOs/Workout/WorkoutSessionsDtos.cs#L14).
- **Последовательность.** Проверяет набор подходов, сессию и упражнение в плане, создаёт результат и строки подходов, вычисляет агрегаты.
- **Связанные вызовы.** [WorkoutLocks.LockSessionAsync](../FitGy/Data/WorkoutLocks.cs#L21), [WorkoutResult.UpdateTotals](../FitGy/Models/Workout/WorkoutResult.cs#L23).
- **Методы контроллера.** `SaveExerciseResult`, `ValidateSets`, `IsPlannedExerciseAsync`, `BuildSets`, `ReplaceSets`.
- **Таблицы и поля.** `WorkoutResults` (`WorkoutResult` · `Id`, `Sets`, `Repetitions`, `Weight`, `DurationSeconds`, `WorkoutId`, `ExerciseId`, `WorkoutSessionId`), `WorkoutSets` (`WorkoutSet` · `Id`, `WorkoutResultId`, `SetNumber`, `Repetitions`, `RepsInReserve`, `Weight`, `DurationSeconds`, `IsCompleted`), `PlanWorkouts` (`PlanWorkout` · `Id`, `Sets`, `Repetitions`, `RepsInReserve`, `Weight`, `WorkoutId`, `ExerciseId`), `Workouts` (`Workout` · `Id`, `Status`), `WorkoutPrograms` (`WorkoutProgram` · `Id`, `Status`), `WorkoutSessions` (`WorkoutSession` · `Id`, `WorkoutId`, `Status`, `PausedAtUtc`).
- **Операции LINQ, EF и сохранения.** `BeginTransactionAsync`, `SingleOrDefaultAsync`, `Add`, `SaveChangesAsync`, `AddRange`, `CommitAsync`, `Any`, `Count`, `Distinct`, `Select`, `AnyAsync`, `ToDictionaryAsync`, `Where`, `RemoveRange`, `Sum`, `Max`.
- **Явные ветки проверки.** `Unauthorized()`, `BadRequest(error)`, `NotFound("Сессия не найдена.")`, `Conflict("Подходы доступны только во время активной, не приостановленной тренировки.")`, `Conflict("Результат упражнения уже существует. Используйте PUT.")`, `NotFound("Результат упражнения не найден.")`, `Conflict("Результат упражнения уже существует.")`.
- **Результат.** HTTP 200 с результатом из действия контроллера. В коде видны статусы 200, 400, 401, 404, 409.

<a id="s135"></a>

#### S135 — Пакетное обновление результата и замена подходов

**Урок 7.1** · высокая · 4 ч на весь урок. **Входные знания.** Уроки 5.4 и 6.4, уникальные индексы и блокировки.

- **Вызов.** `PUT /api/workout-sessions/{id:int}/results/{exerciseId:int}` · `WorkoutSessionsController.UpdateExerciseResult` · [исходник](../FitGy/Controllers/WorkoutController/WorkoutSessionsController.cs#L278) · доступ: вход.
- **Вход.** `int id`, `int exerciseId`, `SaveExerciseResultRequest request`.
- **Именованные контракты.** [SaveExerciseResultRequest](../FitGy/DTOs/Workout/WorkoutSessionsDtos.cs#L23), [SaveWorkoutSetRequest](../FitGy/DTOs/Workout/WorkoutSessionsDtos.cs#L14).
- **Последовательность.** Сверяет ExerciseId в маршруте и DTO, заменяет набор подходов существующего результата и пересчитывает агрегаты.
- **Связанные вызовы.** [WorkoutLocks.LockSessionAsync](../FitGy/Data/WorkoutLocks.cs#L21), [WorkoutResult.UpdateTotals](../FitGy/Models/Workout/WorkoutResult.cs#L23).
- **Методы контроллера.** `SaveExerciseResult`, `ValidateSets`, `IsPlannedExerciseAsync`, `BuildSets`, `ReplaceSets`.
- **Таблицы и поля.** `WorkoutResults` (`WorkoutResult` · `Id`, `Sets`, `Repetitions`, `Weight`, `DurationSeconds`, `WorkoutId`, `ExerciseId`, `WorkoutSessionId`), `WorkoutSets` (`WorkoutSet` · `Id`, `WorkoutResultId`, `SetNumber`, `Repetitions`, `RepsInReserve`, `Weight`, `DurationSeconds`, `IsCompleted`), `PlanWorkouts` (`PlanWorkout` · `Id`, `Sets`, `Repetitions`, `RepsInReserve`, `Weight`, `WorkoutId`, `ExerciseId`), `Workouts` (`Workout` · `Id`, `Status`), `WorkoutPrograms` (`WorkoutProgram` · `Id`, `Status`), `WorkoutSessions` (`WorkoutSession` · `Id`, `WorkoutId`, `Status`, `PausedAtUtc`).
- **Операции LINQ, EF и сохранения.** `BeginTransactionAsync`, `SingleOrDefaultAsync`, `Add`, `SaveChangesAsync`, `AddRange`, `CommitAsync`, `Any`, `Count`, `Distinct`, `Select`, `AnyAsync`, `ToDictionaryAsync`, `Where`, `RemoveRange`, `Sum`, `Max`.
- **Явные ветки проверки.** `Unauthorized()`, `BadRequest("ExerciseId в URL и теле запроса должны совпадать.")`, `BadRequest(error)`, `NotFound("Сессия не найдена.")`, `Conflict("Подходы доступны только во время активной, не приостановленной тренировки.")`, `Conflict("Результат упражнения уже существует. Используйте PUT.")`, `NotFound("Результат упражнения не найден.")`, `Conflict("Результат упражнения уже существует.")`.
- **Результат.** HTTP 200 с результатом из действия контроллера. В коде видны статусы 200, 400, 401, 404, 409.

<a id="s136"></a>

#### S136 — Базовое детальное завершение тренировки

**Урок 7.1** · высокая · 4 ч на весь урок. **Входные знания.** Уроки 5.4 и 6.4, уникальные индексы и блокировки.

- **Вызов.** `POST /api/workout-sessions/{id:int}/complete` · `WorkoutSessionsController.CompleteWorkout` · [исходник](../FitGy/Controllers/WorkoutController/WorkoutSessionsController.cs#L361) · доступ: вход.
- **Вход.** `int id`.
- **Именованные контракты.** [WorkoutSessionResponse](../FitGy/DTOs/Workout/WorkoutSessionsDtos.cs#L5).
- **Последовательность.** Проверяет InProgress и отсутствие паузы, сбрасывает отдых и записывает Completed/Detailed.
- **Связанные вызовы.** [WorkoutLocks.LockSessionAsync](../FitGy/Data/WorkoutLocks.cs#L21).
- **Методы контроллера.** `ToResponse`.
- **Таблицы и поля.** `Workouts` (`Workout` · `Id`, `Status`), `WorkoutPrograms` (`WorkoutProgram` · `Id`, `Status`), `WorkoutSessions` (`WorkoutSession` · `Id`, `WorkoutId`, `StartedAtUtc`, `CompletedAtUtc`, `Status`, `CompletionMode`, `PausedAtUtc`, `RestStartedAtUtc`, `RestDurationSeconds`).
- **Операции LINQ, EF и сохранения.** `BeginTransactionAsync`, `SaveChangesAsync`, `CommitAsync`.
- **Явные ветки проверки.** `Unauthorized()`, `NotFound("Сессия не найдена.")`, `Conflict("Нельзя завершить приостановленную или уже завершённую тренировку.")`.
- **Результат.** `Ok(ToResponse(session))`. В коде видны статусы 200, 401, 404, 409.

<a id="s137"></a>

#### S137 — Восстановление текущего состояния и результатов

**Урок 7.2** · высокая · 5 ч на весь урок. **Входные знания.** Урок 7.1, UTC и конечные состояния.

- **Вызов.** `GET /api/workout-live/workout/{workoutId:int}` · `WorkoutLiveController.State` · [исходник](../FitGy/Controllers/WorkoutController/WorkoutLiveController.cs#L24) · доступ: вход.
- **Вход.** `int workoutId`.
- **Последовательность.** Применяет входные фильтры и правила видимости, затем материализует ответ. Точный состав проекции и сортировки разобран в указанном уроке.
- **Связанные вызовы.** [WorkoutLiveService.GetWorkoutState](../FitGy/Services/WorkoutService/WorkoutLiveService.cs#L60), [FitGyDbContext.WorkoutsForUser](../FitGy/Data/FitGyDbContext.cs#L49), [WorkoutLiveService.Summary](../FitGy/Services/WorkoutService/WorkoutLiveService.cs#L48), [WorkoutLiveService.ActiveSeconds](../FitGy/Services/WorkoutService/WorkoutLiveService.cs#L42), [WorkoutLiveService.ElapsedSeconds](../FitGy/Services/WorkoutService/WorkoutLiveService.cs#L39).
- **Методы контроллера.** `Execute`.
- **Таблицы и поля.** `PlanWorkouts` (`PlanWorkout` · `Id`, `Sets`, `Repetitions`, `RepetitionsMax`, `RepsInReserve`, `Weight`, `Order`, `RestSeconds`, `IsWarmup`, `Notes`, `WorkoutId`), `Exercises` (`Exercise` · `Id`, `Name`, `Status`), `WorkoutSessions` (`WorkoutSession` · `Id`, `WorkoutId`, `StartedAtUtc`, `CompletedAtUtc`, `Status`, `CompletionMode`, `PausedAtUtc`, `TotalPausedSeconds`, `RestStartedAtUtc`, `RestDurationSeconds`, `Rating`), `WorkoutResults` (`WorkoutResult` · `Id`, `Sets`, `Repetitions`, `Weight`, `DurationSeconds`, `WorkoutId`, `ExerciseId`, `WorkoutSessionId`), `WorkoutSets` (`WorkoutSet` · `Id`, `WorkoutResultId`, `SetNumber`, `Repetitions`, `RepsInReserve`, `Weight`, `DurationSeconds`, `IsCompleted`), `Workouts` (`Workout` · `Id`, `Title`, `Date`, `DurationMinutes`, `Status`), `WorkoutPrograms` (`WorkoutProgram` · `Id`, `Name`, `Status`).
- **Операции LINQ, EF и сохранения.** `SingleOrDefaultAsync`, `Select`, `Where`, `AsNoTracking`, `ToListAsync`, `ThenBy`, `OrderBy`, `First`, `Contains`, `Max`.
- **Явные ветки проверки.** `Unauthorized()`, `StatusCode(e.Status, new { error = e.Message })`.
- **Результат.** тренировка, план, сессия, результаты и подходы. В коде видны статусы 200, 401.

<a id="s138"></a>

#### S138 — Старт или возврат существующей сессии

**Урок 7.2** · высокая · 5 ч на весь урок. **Входные знания.** Урок 7.1, UTC и конечные состояния.

- **Вызов.** `POST /api/workout-live/workout/{workoutId:int}/start-or-restore` · `WorkoutLiveController.StartOrRestore` · [исходник](../FitGy/Controllers/WorkoutController/WorkoutLiveController.cs#L28) · доступ: вход.
- **Вход.** `int workoutId`.
- **Именованные контракты.** [LiveException](../FitGy/Services/WorkoutService/WorkoutLiveService.cs#L10).
- **Последовательность.** Проверяет условия вызова, выполняет операции из списка ниже и формирует ответ. Правила перехода и граничные случаи разобраны в уроке.
- **Связанные вызовы.** [WorkoutLiveService.StartOrRestore](../FitGy/Services/WorkoutService/WorkoutLiveService.cs#L102), [WorkoutLiveService.Invalid](../FitGy/Services/WorkoutService/WorkoutLiveService.cs#L21), [WorkoutLocks.LockWorkoutAsync](../FitGy/Data/WorkoutLocks.cs#L8), [WorkoutLiveService.EnsureActive](../FitGy/Services/WorkoutService/WorkoutLiveService.cs#L26), [WorkoutLiveService.Summary](../FitGy/Services/WorkoutService/WorkoutLiveService.cs#L48), [WorkoutLiveService.ActiveSeconds](../FitGy/Services/WorkoutService/WorkoutLiveService.cs#L42), [WorkoutLiveService.ElapsedSeconds](../FitGy/Services/WorkoutService/WorkoutLiveService.cs#L39).
- **Методы контроллера.** `Execute`.
- **Таблицы и поля.** `WorkoutSessions` (`WorkoutSession` · `Id`, `WorkoutId`, `StartedAtUtc`, `CompletedAtUtc`, `Status`, `CompletionMode`, `PausedAtUtc`, `TotalPausedSeconds`, `RestStartedAtUtc`, `RestDurationSeconds`, `Rating`), `WorkoutResults` (`WorkoutResult` · `Id`, `WorkoutId`), `PlanWorkouts` (`PlanWorkout` · `Id`, `WorkoutId`), `Workouts` (`Workout` · `Id`, `Status`), `WorkoutPrograms` (`WorkoutProgram` · `Id`, `Status`).
- **Операции LINQ, EF и сохранения.** `BeginTransactionAsync`, `SingleOrDefaultAsync`, `CommitAsync`, `AnyAsync`, `Add`, `SaveChangesAsync`, `Max`.
- **Явные ветки проверки.** `Unauthorized()`, `StatusCode(e.Status, new { error = e.Message })`.
- **Результат.** серверная сводка новой или существующей сессии. В коде видны статусы 200, 400, 401.

<a id="s139"></a>

#### S139 — Пауза интерактивной сессии

**Урок 7.2** · высокая · 5 ч на весь урок. **Входные знания.** Урок 7.1, UTC и конечные состояния.

- **Вызов.** `POST /api/workout-live/{sessionId:int}/pause` · `WorkoutLiveController.Pause` · [исходник](../FitGy/Controllers/WorkoutController/WorkoutLiveController.cs#L32) · доступ: вход.
- **Вход.** `int sessionId`.
- **Последовательность.** На активной сессии фиксирует время паузы и очищает таймер отдыха.
- **Связанные вызовы.** [WorkoutLiveService.Pause](../FitGy/Services/WorkoutService/WorkoutLiveService.cs#L132), [WorkoutLocks.LockSessionAsync](../FitGy/Data/WorkoutLocks.cs#L21), [WorkoutLiveService.EnsureRunning](../FitGy/Services/WorkoutService/WorkoutLiveService.cs#L32), [WorkoutLiveService.EnsureActive](../FitGy/Services/WorkoutService/WorkoutLiveService.cs#L26), [WorkoutLiveService.Summary](../FitGy/Services/WorkoutService/WorkoutLiveService.cs#L48), [WorkoutLiveService.ActiveSeconds](../FitGy/Services/WorkoutService/WorkoutLiveService.cs#L42), [WorkoutLiveService.ElapsedSeconds](../FitGy/Services/WorkoutService/WorkoutLiveService.cs#L39).
- **Методы контроллера.** `Execute`.
- **Таблицы и поля.** `Workouts` (`Workout` · `Id`, `Status`), `WorkoutPrograms` (`WorkoutProgram` · `Id`, `Status`), `WorkoutSessions` (`WorkoutSession` · `Id`, `WorkoutId`, `StartedAtUtc`, `CompletedAtUtc`, `Status`, `CompletionMode`, `PausedAtUtc`, `TotalPausedSeconds`, `RestStartedAtUtc`, `RestDurationSeconds`, `Rating`).
- **Операции LINQ, EF и сохранения.** `BeginTransactionAsync`, `SaveChangesAsync`, `CommitAsync`, `Max`.
- **Явные ветки проверки.** `Unauthorized()`, `StatusCode(e.Status, new { error = e.Message })`.
- **Результат.** сводка с временем паузы и остановленным отдыхом. В коде видны статусы 200, 401.

<a id="s140"></a>

#### S140 — Возобновление после паузы

**Урок 7.2** · высокая · 5 ч на весь урок. **Входные знания.** Урок 7.1, UTC и конечные состояния.

- **Вызов.** `POST /api/workout-live/{sessionId:int}/resume` · `WorkoutLiveController.Resume` · [исходник](../FitGy/Controllers/WorkoutController/WorkoutLiveController.cs#L36) · доступ: вход.
- **Вход.** `int sessionId`.
- **Последовательность.** Вычисляет длительность последней паузы и прибавляет её к накопленной.
- **Связанные вызовы.** [WorkoutLiveService.Resume](../FitGy/Services/WorkoutService/WorkoutLiveService.cs#L144), [WorkoutLocks.LockSessionAsync](../FitGy/Data/WorkoutLocks.cs#L21), [WorkoutLiveService.EnsureActive](../FitGy/Services/WorkoutService/WorkoutLiveService.cs#L26), [WorkoutLiveService.ElapsedSeconds](../FitGy/Services/WorkoutService/WorkoutLiveService.cs#L39), [WorkoutLiveService.Summary](../FitGy/Services/WorkoutService/WorkoutLiveService.cs#L48), [WorkoutLiveService.ActiveSeconds](../FitGy/Services/WorkoutService/WorkoutLiveService.cs#L42).
- **Методы контроллера.** `Execute`.
- **Таблицы и поля.** `Workouts` (`Workout` · `Id`, `Status`), `WorkoutPrograms` (`WorkoutProgram` · `Id`, `Status`), `WorkoutSessions` (`WorkoutSession` · `Id`, `WorkoutId`, `StartedAtUtc`, `CompletedAtUtc`, `Status`, `CompletionMode`, `PausedAtUtc`, `TotalPausedSeconds`, `RestStartedAtUtc`, `RestDurationSeconds`, `Rating`).
- **Операции LINQ, EF и сохранения.** `BeginTransactionAsync`, `SaveChangesAsync`, `CommitAsync`, `Max`.
- **Явные ветки проверки.** `Unauthorized()`, `StatusCode(e.Status, new { error = e.Message })`.
- **Результат.** сводка после учёта завершённой паузы. В коде видны статусы 200, 401.

<a id="s141"></a>

#### S141 — Запуск таймера отдыха

**Урок 7.2** · высокая · 5 ч на весь урок. **Входные знания.** Урок 7.1, UTC и конечные состояния.

- **Вызов.** `POST /api/workout-live/{sessionId:int}/rest/start` · `WorkoutLiveController.StartRest` · [исходник](../FitGy/Controllers/WorkoutController/WorkoutLiveController.cs#L40) · доступ: вход.
- **Вход.** `int sessionId`, `WorkoutLiveService.RestInput request`.
- **Именованные контракты.** [RestInput](../FitGy/Services/WorkoutService/WorkoutLiveService.cs#L17), [LiveException](../FitGy/Services/WorkoutService/WorkoutLiveService.cs#L10).
- **Последовательность.** Сохраняет начало и длительность таймера после проверки активной сессии.
- **Связанные вызовы.** [WorkoutLiveService.StartRest](../FitGy/Services/WorkoutService/WorkoutLiveService.cs#L156), [WorkoutLiveService.Invalid](../FitGy/Services/WorkoutService/WorkoutLiveService.cs#L21), [WorkoutLocks.LockSessionAsync](../FitGy/Data/WorkoutLocks.cs#L21), [WorkoutLiveService.EnsureRunning](../FitGy/Services/WorkoutService/WorkoutLiveService.cs#L32), [WorkoutLiveService.EnsureActive](../FitGy/Services/WorkoutService/WorkoutLiveService.cs#L26), [WorkoutLiveService.ElapsedSeconds](../FitGy/Services/WorkoutService/WorkoutLiveService.cs#L39), [WorkoutLiveService.Summary](../FitGy/Services/WorkoutService/WorkoutLiveService.cs#L48), [WorkoutLiveService.ActiveSeconds](../FitGy/Services/WorkoutService/WorkoutLiveService.cs#L42).
- **Методы контроллера.** `Execute`.
- **Таблицы и поля.** `Workouts` (`Workout` · `Id`, `Status`), `WorkoutPrograms` (`WorkoutProgram` · `Id`, `Status`), `WorkoutSessions` (`WorkoutSession` · `Id`, `WorkoutId`, `StartedAtUtc`, `CompletedAtUtc`, `Status`, `CompletionMode`, `PausedAtUtc`, `TotalPausedSeconds`, `RestStartedAtUtc`, `RestDurationSeconds`, `Rating`).
- **Операции LINQ, EF и сохранения.** `BeginTransactionAsync`, `SaveChangesAsync`, `CommitAsync`, `Max`.
- **Явные ветки проверки.** `Unauthorized()`, `StatusCode(e.Status, new { error = e.Message })`.
- **Результат.** сводка с длительностью и остатком отдыха. В коде видны статусы 200, 400, 401.

<a id="s142"></a>

#### S142 — Остановка таймера отдыха

**Урок 7.2** · высокая · 5 ч на весь урок. **Входные знания.** Урок 7.1, UTC и конечные состояния.

- **Вызов.** `POST /api/workout-live/{sessionId:int}/rest/stop` · `WorkoutLiveController.StopRest` · [исходник](../FitGy/Controllers/WorkoutController/WorkoutLiveController.cs#L44) · доступ: вход.
- **Вход.** `int sessionId`.
- **Последовательность.** Сбрасывает состояние активного таймера отдыха.
- **Связанные вызовы.** [WorkoutLiveService.StopRest](../FitGy/Services/WorkoutService/WorkoutLiveService.cs#L173), [WorkoutLocks.LockSessionAsync](../FitGy/Data/WorkoutLocks.cs#L21), [WorkoutLiveService.EnsureRunning](../FitGy/Services/WorkoutService/WorkoutLiveService.cs#L32), [WorkoutLiveService.EnsureActive](../FitGy/Services/WorkoutService/WorkoutLiveService.cs#L26), [WorkoutLiveService.Summary](../FitGy/Services/WorkoutService/WorkoutLiveService.cs#L48), [WorkoutLiveService.ActiveSeconds](../FitGy/Services/WorkoutService/WorkoutLiveService.cs#L42), [WorkoutLiveService.ElapsedSeconds](../FitGy/Services/WorkoutService/WorkoutLiveService.cs#L39).
- **Методы контроллера.** `Execute`.
- **Таблицы и поля.** `Workouts` (`Workout` · `Id`, `Status`), `WorkoutPrograms` (`WorkoutProgram` · `Id`, `Status`), `WorkoutSessions` (`WorkoutSession` · `Id`, `WorkoutId`, `StartedAtUtc`, `CompletedAtUtc`, `Status`, `CompletionMode`, `PausedAtUtc`, `TotalPausedSeconds`, `RestStartedAtUtc`, `RestDurationSeconds`, `Rating`).
- **Операции LINQ, EF и сохранения.** `BeginTransactionAsync`, `SaveChangesAsync`, `CommitAsync`, `Max`.
- **Явные ветки проверки.** `Unauthorized()`, `StatusCode(e.Status, new { error = e.Message })`.
- **Результат.** сводка без активного таймера. В коде видны статусы 200, 401.

<a id="s143"></a>

#### S143 — Быстрая отметка выполнения тренировки

**Урок 7.3** · высокая · 5 ч на весь урок. **Входные знания.** Уроки 7.1–7.2, транзакции и агрегаты.

- **Вызов.** `POST /api/workout-sessions/workout/{workoutId:int}/quick-complete` · `WorkoutCompletionController.QuickComplete` · [исходник](../FitGy/Controllers/WorkoutController/WorkoutCompletionController.cs#L16) · доступ: вход.
- **Вход.** `int workoutId`.
- **Именованные контракты.** [CompletionResponse](../FitGy/Services/WorkoutService/WorkoutCompletionService.cs#L10).
- **Последовательность.** Проверяет условия вызова, выполняет операции из списка ниже и формирует ответ. Правила перехода и граничные случаи разобраны в уроке.
- **Связанные вызовы.** [WorkoutCompletionService.MarkQuickAsync](../FitGy/Services/WorkoutService/WorkoutCompletionService.cs#L22), [WorkoutLocks.LockWorkoutAsync](../FitGy/Data/WorkoutLocks.cs#L8), [WorkoutCompletionService.Response](../FitGy/Services/WorkoutService/WorkoutCompletionService.cs#L19).
- **Таблицы и поля.** `WorkoutSessions` (`WorkoutSession` · `Id`, `WorkoutId`, `StartedAtUtc`, `CompletedAtUtc`, `Status`, `CompletionMode`), `WorkoutResults` (`WorkoutResult` · `Id`, `WorkoutId`), `Workouts` (`Workout` · `Id`, `Status`), `WorkoutPrograms` (`WorkoutProgram` · `Id`, `UserId`, `Status`).
- **Операции LINQ, EF и сохранения.** `BeginTransactionAsync`, `FirstOrDefaultAsync`, `AsNoTracking`, `AnyAsync`, `Add`, `SaveChangesAsync`, `CommitAsync`.
- **Явные ветки проверки.** `Unauthorized()`, `StatusCode(ex.StatusCode, new { error = ex.Message })`.
- **Результат.** `CompletionResponse` со статусом Completed и режимом Quick. В коде видны статусы 200, 400, 401, 404, 409.

<a id="s144"></a>

#### S144 — Отмена быстрой отметки

**Урок 7.3** · высокая · 5 ч на весь урок. **Входные знания.** Уроки 7.1–7.2, транзакции и агрегаты.

- **Вызов.** `POST /api/workout-sessions/workout/{workoutId:int}/undo-quick-complete` · `WorkoutCompletionController.UndoQuickComplete` · [исходник](../FitGy/Controllers/WorkoutController/WorkoutCompletionController.cs#L25) · доступ: вход.
- **Вход.** `int workoutId`.
- **Последовательность.** Проверяет условия вызова, выполняет операции из списка ниже и формирует ответ. Правила перехода и граничные случаи разобраны в уроке.
- **Связанные вызовы.** [WorkoutCompletionService.UndoQuickAsync](../FitGy/Services/WorkoutService/WorkoutCompletionService.cs#L63), [WorkoutLocks.LockWorkoutAsync](../FitGy/Data/WorkoutLocks.cs#L8).
- **Таблицы и поля.** `WorkoutSessions` (`WorkoutSession` · `Id`, `WorkoutId`, `Status`, `CompletionMode`), `WorkoutResults` (`WorkoutResult` · `Id`, `WorkoutId`, `WorkoutSessionId`), `Workouts` (`Workout` · `Id`, `Status`), `WorkoutPrograms` (`WorkoutProgram` · `Id`, `UserId`, `Status`).
- **Операции LINQ, EF и сохранения.** `BeginTransactionAsync`, `ToListAsync`, `FromSqlInterpolated`, `FirstOrDefault`, `AnyAsync`, `Remove`, `SaveChangesAsync`, `CommitAsync`.
- **Явные ветки проверки.** `Unauthorized()`, `StatusCode(ex.StatusCode, new { error = ex.Message })`.
- **Результат.** состояние NotStarted после удаления быстрой отметки. В коде видны статусы 200, 400, 401, 404, 409.

<a id="s145"></a>

#### S145 — Сохранение одного подхода

**Урок 7.3** · высокая · 5 ч на весь урок. **Входные знания.** Уроки 7.1–7.2, транзакции и агрегаты.

- **Вызов.** `PUT /api/workout-live/{sessionId:int}/exercises/{exerciseId:int}/sets/{setNumber:int}` · `WorkoutLiveController.SaveSet` · [исходник](../FitGy/Controllers/WorkoutController/WorkoutLiveController.cs#L48) · доступ: вход.
- **Вход.** `int sessionId`, `int exerciseId`, `int setNumber`, `WorkoutLiveService.SetInput request`.
- **Именованные контракты.** [SetInput](../FitGy/Services/WorkoutService/WorkoutLiveService.cs#L15), [LiveException](../FitGy/Services/WorkoutService/WorkoutLiveService.cs#L10).
- **Последовательность.** Под блокировкой сессии сохраняет подход по номеру и пересчитывает итог упражнения из завершённых подходов.
- **Связанные вызовы.** [WorkoutLiveService.UpsertSet](../FitGy/Services/WorkoutService/WorkoutLiveService.cs#L185), [WorkoutLiveService.Invalid](../FitGy/Services/WorkoutService/WorkoutLiveService.cs#L21), [WorkoutLocks.LockSessionAsync](../FitGy/Data/WorkoutLocks.cs#L21), [WorkoutLiveService.EnsureRunning](../FitGy/Services/WorkoutService/WorkoutLiveService.cs#L32), [WorkoutLiveService.EnsureActive](../FitGy/Services/WorkoutService/WorkoutLiveService.cs#L26), [WorkoutResult.UpdateTotals](../FitGy/Models/Workout/WorkoutResult.cs#L23).
- **Методы контроллера.** `Execute`.
- **Таблицы и поля.** `PlanWorkouts` (`PlanWorkout` · `Id`, `Sets`, `Repetitions`, `RepsInReserve`, `Weight`, `WorkoutId`, `ExerciseId`), `WorkoutResults` (`WorkoutResult` · `Id`, `Sets`, `Repetitions`, `Weight`, `DurationSeconds`, `WorkoutId`, `ExerciseId`, `WorkoutSessionId`), `WorkoutSets` (`WorkoutSet` · `Id`, `WorkoutResultId`, `SetNumber`, `Repetitions`, `RepsInReserve`, `Weight`, `DurationSeconds`, `IsCompleted`), `Workouts` (`Workout` · `Id`, `Status`), `WorkoutPrograms` (`WorkoutProgram` · `Id`, `Status`), `WorkoutSessions` (`WorkoutSession` · `Id`, `WorkoutId`, `Status`, `CompletionMode`, `PausedAtUtc`).
- **Операции LINQ, EF и сохранения.** `BeginTransactionAsync`, `AnyAsync`, `SingleOrDefaultAsync`, `Add`, `SaveChangesAsync`, `ToListAsync`, `Where`, `AsNoTracking`, `CommitAsync`, `Sum`, `Max`, `Select`.
- **Явные ветки проверки.** `Unauthorized()`, `StatusCode(e.Status, new { error = e.Message })`.
- **Результат.** итоги результата и записанный подход. В коде видны статусы 200, 400, 401.

<a id="s146"></a>

#### S146 — Замена упражнения во время сессии

**Урок 7.3** · высокая · 5 ч на весь урок. **Входные знания.** Уроки 7.1–7.2, транзакции и агрегаты.

- **Вызов.** `POST /api/workout-live/{sessionId:int}/replace-exercise` · `WorkoutLiveController.Replace` · [исходник](../FitGy/Controllers/WorkoutController/WorkoutLiveController.cs#L53) · доступ: вход.
- **Вход.** `int sessionId`, `WorkoutLiveService.ReplacementInput request`.
- **Именованные контракты.** [ReplacementInput](../FitGy/Services/WorkoutService/WorkoutLiveService.cs#L18), [LiveException](../FitGy/Services/WorkoutService/WorkoutLiveService.cs#L10).
- **Последовательность.** Под блокировкой проверяет принадлежность строки, отсутствие результатов по упражнению и совместимость по мышцам и инвентарю.
- **Связанные вызовы.** [WorkoutLiveService.ReplaceExercise](../FitGy/Services/WorkoutService/WorkoutLiveService.cs#L228), [WorkoutLiveService.Invalid](../FitGy/Services/WorkoutService/WorkoutLiveService.cs#L21), [WorkoutLocks.LockSessionAsync](../FitGy/Data/WorkoutLocks.cs#L21), [WorkoutLiveService.EnsureRunning](../FitGy/Services/WorkoutService/WorkoutLiveService.cs#L32), [WorkoutLiveService.EnsureActive](../FitGy/Services/WorkoutService/WorkoutLiveService.cs#L26), [WorkoutEditingService.ReadMatchingExclusionsAsync](../FitGy/Services/WorkoutService/WorkoutEditingService.cs#L34), [ExerciseSelectionService.ReadExclusions](../FitGy/Services/WorkoutService/ExerciseSelectionService.cs#L28), [ExerciseSelectionService.Normalize](../FitGy/Services/WorkoutService/ExerciseSelectionService.cs#L26).
- **Методы контроллера.** `Execute`.
- **Таблицы и поля.** `PlanWorkouts` (`PlanWorkout` · `Id`, `RepetitionsMax`, `RepsInReserve`, `Weight`, `WorkoutId`, `ExerciseId`), `WorkoutResults` (`WorkoutResult` · `Id`, `Weight`, `WorkoutId`, `ExerciseId`), `TrainingSettings` (`TrainingSettings` · `UserId`, `EquipmentIds`, `Restrictions`), `ExerciseMuscles` (`ExerciseMuscle` · `ExerciseId`, `MuscleId`, `IsPrimary`), `Exercises` (`Exercise` · `Id`, `Name`, `Status`, `IsBodyweight`), `ExerciseEquipments` (`ExerciseEquipment` · `ExerciseId`, `EquipmentId`), `Workouts` (`Workout` · `Id`, `Status`), `WorkoutPrograms` (`WorkoutProgram` · `Id`, `UserId`, `Name`, `Status`), `WorkoutSessions` (`WorkoutSession` · `Id`, `WorkoutId`, `Status`, `CompletionMode`, `PausedAtUtc`).
- **Операции LINQ, EF и сохранения.** `BeginTransactionAsync`, `SingleOrDefaultAsync`, `AnyAsync`, `AsNoTracking`, `ToListAsync`, `Select`, `Where`, `Any`, `Contains`, `ToHashSet`, `SaveChangesAsync`, `CommitAsync`, `Add`.
- **Явные ветки проверки.** `Unauthorized()`, `StatusCode(e.Status, new { error = e.Message })`.
- **Результат.** сведения о замене и новой записи плана. В коде видны статусы 200, 400, 401.

<a id="s147"></a>

#### S147 — Детальное завершение с отзывом

**Урок 7.3** · высокая · 5 ч на весь урок. **Входные знания.** Уроки 7.1–7.2, транзакции и агрегаты.

- **Вызов.** `POST /api/workout-live/{sessionId:int}/finish` · `WorkoutLiveController.Finish` · [исходник](../FitGy/Controllers/WorkoutController/WorkoutLiveController.cs#L58) · доступ: вход.
- **Вход.** `int sessionId`, `WorkoutLiveService.FinishInput request`.
- **Именованные контракты.** [FinishInput](../FitGy/Services/WorkoutService/WorkoutLiveService.cs#L19), [LiveException](../FitGy/Services/WorkoutService/WorkoutLiveService.cs#L10).
- **Последовательность.** Проверяет оценку и отзыв, статус и паузу, закрывает отдыхающий таймер и записывает Detailed, не требуя подходов.
- **Связанные вызовы.** [WorkoutLiveService.Finish](../FitGy/Services/WorkoutService/WorkoutLiveService.cs#L277), [WorkoutLiveService.Invalid](../FitGy/Services/WorkoutService/WorkoutLiveService.cs#L21), [WorkoutLocks.LockSessionAsync](../FitGy/Data/WorkoutLocks.cs#L21), [WorkoutLiveService.EnsureRunning](../FitGy/Services/WorkoutService/WorkoutLiveService.cs#L32), [WorkoutLiveService.EnsureActive](../FitGy/Services/WorkoutService/WorkoutLiveService.cs#L26), [WorkoutLiveService.Summary](../FitGy/Services/WorkoutService/WorkoutLiveService.cs#L48), [WorkoutLiveService.ActiveSeconds](../FitGy/Services/WorkoutService/WorkoutLiveService.cs#L42), [WorkoutLiveService.ElapsedSeconds](../FitGy/Services/WorkoutService/WorkoutLiveService.cs#L39).
- **Методы контроллера.** `Execute`.
- **Таблицы и поля.** `Workouts` (`Workout` · `Id`, `Status`), `WorkoutPrograms` (`WorkoutProgram` · `Id`, `Status`), `WorkoutSessions` (`WorkoutSession` · `Id`, `WorkoutId`, `StartedAtUtc`, `CompletedAtUtc`, `Status`, `CompletionMode`, `PausedAtUtc`, `TotalPausedSeconds`, `RestStartedAtUtc`, `RestDurationSeconds`, `Rating`).
- **Операции LINQ, EF и сохранения.** `BeginTransactionAsync`, `SaveChangesAsync`, `CommitAsync`, `Max`.
- **Явные ветки проверки.** `Unauthorized()`, `StatusCode(e.Status, new { error = e.Message })`.
- **Результат.** сводка с завершением Detailed. В коде видны статусы 200, 400, 401.

<a id="s148"></a>

#### S148 — Рекомендации по прогрессии нагрузки

**Урок 7.4** · высокая · 4 ч на весь урок. **Входные знания.** Уроки 6.2 и 7.3, группировки и RIR.

- **Вызов.** `GET /api/workout-guidance/workouts/{workoutId:int}/progression` · `WorkoutGuidanceController.Progression` · [исходник](../FitGy/Controllers/WorkoutController/WorkoutGuidanceController.cs#L19) · доступ: вход.
- **Вход.** `int workoutId`.
- **Именованные контракты.** [Recommendation](../FitGy/Services/WorkoutService/WorkoutProgressionService.cs#L8).
- **Последовательность.** Подбирает историю выполненных подходов по упражнению и выдаёт совет по текущим целям.
- **Связанные вызовы.** [WorkoutProgressionService.GetAsync](../FitGy/Services/WorkoutService/WorkoutProgressionService.cs#L17), [FitGyDbContext.WorkoutsForUser](../FitGy/Data/FitGyDbContext.cs#L49), [WorkoutProgressionService.Keep](../FitGy/Services/WorkoutService/WorkoutProgressionService.cs#L110), [WorkoutProgressionService.Assess](../FitGy/Services/WorkoutService/WorkoutProgressionService.cs#L114).
- **Таблицы и поля.** `PlanWorkouts` (`PlanWorkout` · `Id`, `Sets`, `Repetitions`, `RepetitionsMax`, `RepsInReserve`, `Weight`, `Order`, `IsWarmup`, `WorkoutId`, `ExerciseId`), `Exercises` (`Exercise` · `Id`, `Name`, `Status`, `IsBodyweight`), `WorkoutResults` (`WorkoutResult` · `Id`, `Sets`, `Repetitions`, `Weight`, `WorkoutId`, `ExerciseId`, `WorkoutSessionId`), `WorkoutSessions` (`WorkoutSession` · `Id`, `WorkoutId`, `CompletedAtUtc`, `Status`, `CompletionMode`), `WorkoutSets` (`WorkoutSet` · `Id`, `WorkoutResultId`, `SetNumber`, `Repetitions`, `RepsInReserve`, `Weight`, `IsCompleted`), `Workouts` (`Workout` · `Id`, `IsRecovery`, `Date`, `Status`), `WorkoutPrograms` (`WorkoutProgram` · `Id`, `UserId`, `Name`, `Status`).
- **Операции LINQ, EF и сохранения.** `SingleOrDefaultAsync`, `Select`, `Where`, `AsNoTracking`, `ToListAsync`, `ThenBy`, `OrderBy`, `First`, `Any`, `Distinct`, `Contains`, `GroupBy`, `Take`, `ThenByDescending`, `OrderByDescending`, `SelectMany`, `ToDictionaryAsync`, `ToLookup`, `Add`.
- **Явные ветки проверки.** `Unauthorized()`.
- **Результат.** `result is null ? NotFound() : Ok(result)`. В коде видны статусы 200, 401, 404.

<a id="s149"></a>

#### S149 — Рекомендации по подготовке и заминке

**Урок 7.4** · высокая · 4 ч на весь урок. **Входные знания.** Уроки 6.2 и 7.3, группировки и RIR.

- **Вызов.** `GET /api/workout-guidance/workouts/{workoutId:int}/preparation` · `WorkoutGuidanceController.Preparation` · [исходник](../FitGy/Controllers/WorkoutController/WorkoutGuidanceController.cs#L27) · доступ: вход.
- **Вход.** `int workoutId`.
- **Последовательность.** Формирует серверные подсказки, длительность разминки и заминки и ограничения из анкеты.
- **Связанные вызовы.** [WorkoutProgressionService.PreparationAsync](../FitGy/Services/WorkoutService/WorkoutProgressionService.cs#L142), [FitGyDbContext.WorkoutsForUser](../FitGy/Data/FitGyDbContext.cs#L49).
- **Таблицы и поля.** `WorkoutPrograms` (`WorkoutProgram` · `Id`, `UserId`, `Goal`), `TrainingSettings` (`TrainingSettings` · `UserId`, `Goal`, `Restrictions`), `Workouts` (`Workout` · `Id`, `DurationMinutes`, `WorkoutProgramId`).
- **Операции LINQ, EF и сохранения.** `SingleOrDefaultAsync`, `Select`, `Where`, `AsNoTracking`, `First`, `Min`, `Max`.
- **Явные ветки проверки.** `Unauthorized()`.
- **Результат.** `result is null ? NotFound() : Ok(result)`. В коде видны статусы 200, 401, 404.

<a id="s150"></a>

#### S150 — Список замеров с фильтром и пагинацией

**Урок 8.1** · базовая · 3 ч на весь урок. **Входные знания.** Уроки 2.3 и 5.3, nullable числа, уникальность.

- **Вызов.** `GET /api/progress/measurements` · `ProgressController.Measurements` · [исходник](../FitGy/Controllers/ProgressController.cs#L66) · доступ: вход.
- **Вход.** `DateOnly? from`, `DateOnly? to`, `int skip = 0`, `int take = 100`.
- **Последовательность.** Применяет входные фильтры и правила видимости, затем материализует ответ. Точный состав проекции и сортировки разобран в указанном уроке.
- **Таблицы и поля.** `BodyMeasurements` (`BodyMeasurement` · `Id`, `UserId`, `Date`).
- **Операции LINQ, EF и сохранения.** `Where`, `AsNoTracking`, `CountAsync`, `ToListAsync`, `Take`, `Skip`, `ThenByDescending`, `OrderByDescending`, `Select`.
- **Явные ветки проверки.** `Unauthorized()`, `BadRequest("Дата начала позже даты окончания.")`.
- **Результат.** `Ok(new { Total = total, Skip = skip, Take = take, Items = rows.Select(ToResponse).ToArray() })`. В коде видны статусы 200, 400, 401.

<a id="s151"></a>

#### S151 — Чтение одного замера

**Урок 8.1** · базовая · 3 ч на весь урок. **Входные знания.** Уроки 2.3 и 5.3, nullable числа, уникальность.

- **Вызов.** `GET /api/progress/measurements/{id:int}` · `ProgressController.Measurement` · [исходник](../FitGy/Controllers/ProgressController.cs#L83) · доступ: вход.
- **Вход.** `int id`.
- **Именованные контракты.** [MeasurementResponse](../FitGy/DTOs/Progress/ProgressDtos.cs#L16).
- **Последовательность.** Применяет входные фильтры и правила видимости, затем материализует ответ. Точный состав проекции и сортировки разобран в указанном уроке.
- **Методы контроллера.** `ToResponse`.
- **Таблицы и поля.** `BodyMeasurements` (`BodyMeasurement` · `Id`, `UserId`, `Date`, `WeightKg`, `ChestCm`, `WaistCm`, `HipsCm`, `BicepsCm`, `ThighCm`, `NeckCm`, `Notes`).
- **Операции LINQ, EF и сохранения.** `SingleOrDefaultAsync`, `AsNoTracking`.
- **Явные ветки проверки.** `Unauthorized()`.
- **Результат.** `m == null ? NotFound() : Ok(ToResponse(m))`. В коде видны статусы 200, 401, 404.

<a id="s152"></a>

#### S152 — Запись замера тела

**Урок 8.1** · базовая · 3 ч на весь урок. **Входные знания.** Уроки 2.3 и 5.3, nullable числа, уникальность.

- **Вызов.** `POST /api/progress/measurements` · `ProgressController.Create` · [исходник](../FitGy/Controllers/ProgressController.cs#L92) · доступ: вход.
- **Вход.** `SaveMeasurementRequest request`.
- **Именованные контракты.** [SaveMeasurementRequest](../FitGy/DTOs/Progress/ProgressDtos.cs#L5), [MeasurementResponse](../FitGy/DTOs/Progress/ProgressDtos.cs#L16).
- **Последовательность.** Проверяет дату и диапазоны замеров, создаёт запись владельца, при уникальном конфликте по дате возвращает 409.
- **Методы контроллера.** `Validate`, `Apply`, `ToResponse`.
- **Таблицы и поля.** `BodyMeasurements` (`BodyMeasurement` · `Id`, `UserId`, `Date`, `WeightKg`, `ChestCm`, `WaistCm`, `HipsCm`, `BicepsCm`, `ThighCm`, `NeckCm`, `Notes`).
- **Операции LINQ, EF и сохранения.** `Add`, `SaveChangesAsync`.
- **Явные ветки проверки.** `Unauthorized()`, `BadRequest(error)`, `Conflict("За эту дату уже есть измерение. Измени существующую запись.")`.
- **Результат.** `CreatedAtAction(nameof(Measurement), new { id = m.Id }, ToResponse(m))`. В коде видны статусы 201, 400, 401, 409.

<a id="s153"></a>

#### S153 — Редактирование замера тела

**Урок 8.1** · базовая · 3 ч на весь урок. **Входные знания.** Уроки 2.3 и 5.3, nullable числа, уникальность.

- **Вызов.** `PUT /api/progress/measurements/{id:int}` · `ProgressController.Update` · [исходник](../FitGy/Controllers/ProgressController.cs#L107) · доступ: вход.
- **Вход.** `int id`, `SaveMeasurementRequest request`.
- **Именованные контракты.** [SaveMeasurementRequest](../FitGy/DTOs/Progress/ProgressDtos.cs#L5), [MeasurementResponse](../FitGy/DTOs/Progress/ProgressDtos.cs#L16).
- **Последовательность.** Загружает целевую запись, проверяет вход и связанные данные, применяет изменения и сохраняет.
- **Методы контроллера.** `Validate`, `Apply`, `ToResponse`.
- **Таблицы и поля.** `BodyMeasurements` (`BodyMeasurement` · `Id`, `UserId`, `Date`, `WeightKg`, `ChestCm`, `WaistCm`, `HipsCm`, `BicepsCm`, `ThighCm`, `NeckCm`, `Notes`).
- **Операции LINQ, EF и сохранения.** `SingleOrDefaultAsync`, `SaveChangesAsync`.
- **Явные ветки проверки.** `Unauthorized()`, `BadRequest(error)`, `NotFound()`, `Conflict("За эту дату уже есть другое измерение.")`.
- **Результат.** `Ok(ToResponse(m))`. В коде видны статусы 200, 400, 401, 404, 409.

<a id="s154"></a>

#### S154 — Удаление замера тела

**Урок 8.1** · базовая · 3 ч на весь урок. **Входные знания.** Уроки 2.3 и 5.3, nullable числа, уникальность.

- **Вызов.** `DELETE /api/progress/measurements/{id:int}` · `ProgressController.Delete` · [исходник](../FitGy/Controllers/ProgressController.cs#L122) · доступ: вход.
- **Вход.** `int id`.
- **Последовательность.** Проверяет существование и допустимость удаления с учётом владельца, состояния и связей, затем удаляет запись.
- **Таблицы и поля.** `BodyMeasurements` (`BodyMeasurement` · `Id`, `UserId`).
- **Операции LINQ, EF и сохранения.** `SingleOrDefaultAsync`, `Remove`, `SaveChangesAsync`.
- **Явные ветки проверки.** `Unauthorized()`, `NotFound()`.
- **Результат.** `NoContent()`. В коде видны статусы 204, 401, 404.

<a id="s155"></a>

#### S155 — Динамика веса

**Урок 8.1** · базовая · 3 ч на весь урок. **Входные знания.** Уроки 2.3 и 5.3, nullable числа, уникальность.

- **Вызов.** `GET /api/progress/weight-trend` · `ProgressController.WeightTrend` · [исходник](../FitGy/Controllers/ProgressController.cs#L133) · доступ: вход.
- **Вход.** `DateOnly? from`, `DateOnly? to`.
- **Последовательность.** Применяет входные фильтры и правила видимости, затем материализует ответ. Точный состав проекции и сортировки разобран в указанном уроке.
- **Методы контроллера.** `InvalidRange`.
- **Таблицы и поля.** `BodyMeasurements` (`BodyMeasurement` · `Id`, `UserId`, `Date`, `WeightKg`).
- **Операции LINQ, EF и сохранения.** `ToListAsync`, `Select`, `OrderBy`, `Where`, `AsNoTracking`.
- **Явные ветки проверки.** `Unauthorized()`, `BadRequest("Период должен составлять от 1 до 366 дней.")`.
- **Результат.** точки и изменение веса `ChangeKg`. В коде видны статусы 200, 400, 401.

<a id="s156"></a>

#### S156 — Статистика тренировок за период

**Урок 8.2** · средняя · 4 ч на весь урок. **Входные знания.** Уроки 4.5, 7.3 и 8.1, SQL joins и агрегаты.

- **Вызов.** `GET /api/progress/workouts` · `ProgressController.WorkoutStats` · [исходник](../FitGy/Controllers/ProgressController.cs#L148) · доступ: вход.
- **Вход.** `DateOnly? from`, `DateOnly? to`.
- **Именованные контракты.** [Statistics](../FitGy/Services/WorkoutService/WorkoutStatisticsService.cs#L9), [WeekSummary](../FitGy/Services/WorkoutService/WorkoutStatisticsService.cs#L8), [CompletedSetRow](../FitGy/Services/WorkoutService/WorkoutStatisticsService.cs#L29).
- **Последовательность.** Проверяет период и сводит сессии, подходы, рейтинг, время и недельные показатели.
- **Связанные вызовы.** [WorkoutStatisticsService.GetStatisticsAsync](../FitGy/Services/WorkoutService/WorkoutStatisticsService.cs#L32), [FitGyDbContext.WorkoutsForUser](../FitGy/Data/FitGyDbContext.cs#L49), [WorkoutStatisticsService.CompletedSets](../FitGy/Services/WorkoutService/WorkoutStatisticsService.cs#L106).
- **Методы контроллера.** `InvalidRange`.
- **Таблицы и поля.** `WorkoutResults` (`WorkoutResult` · `Id`, `Repetitions`, `Weight`, `WorkoutId`, `ExerciseId`, `WorkoutSessionId`), `WorkoutSessions` (`WorkoutSession` · `Id`, `WorkoutId`, `StartedAtUtc`, `CompletedAtUtc`, `Status`, `CompletionMode`, `TotalPausedSeconds`, `Rating`), `WorkoutSets` (`WorkoutSet` · `Id`, `WorkoutResultId`, `Repetitions`, `Weight`, `IsCompleted`), `Exercises` (`Exercise` · `Id`, `Name`, `Status`), `Workouts` (`Workout` · `Id`, `Date`, `Status`), `WorkoutPrograms` (`WorkoutProgram` · `Id`, `UserId`, `Name`, `Status`).
- **Операции LINQ, EF и сохранения.** `ToListAsync`, `Select`, `Where`, `AsNoTracking`, `Any`, `Contains`, `Count`, `Sum`, `Max`, `OrderBy`, `GroupBy`, `Average`.
- **Явные ветки проверки.** `Unauthorized()`, `BadRequest("Период должен составлять от 1 до 366 дней.")`.
- **Результат.** `Ok(await workoutStatistics.GetStatisticsAsync(userId, start, end, ct))`. В коде видны статусы 200, 400, 401.

<a id="s157"></a>

#### S157 — Личные рекорды по упражнениям

**Урок 8.2** · средняя · 4 ч на весь урок. **Входные знания.** Уроки 4.5, 7.3 и 8.1, SQL joins и агрегаты.

- **Вызов.** `GET /api/progress/records` · `ProgressController.PersonalRecords` · [исходник](../FitGy/Controllers/ProgressController.cs#L159) · доступ: вход.
- **Вход.** `DateOnly? from`, `DateOnly? to`.
- **Именованные контракты.** [PersonalRecord](../FitGy/Services/WorkoutService/WorkoutStatisticsService.cs#L20), [CompletedSetRow](../FitGy/Services/WorkoutService/WorkoutStatisticsService.cs#L29).
- **Последовательность.** Применяет входные фильтры и правила видимости, затем материализует ответ. Точный состав проекции и сортировки разобран в указанном уроке.
- **Связанные вызовы.** [WorkoutStatisticsService.GetRecordsAsync](../FitGy/Services/WorkoutService/WorkoutStatisticsService.cs#L82), [WorkoutStatisticsService.CompletedSets](../FitGy/Services/WorkoutService/WorkoutStatisticsService.cs#L106), [FitGyDbContext.WorkoutsForUser](../FitGy/Data/FitGyDbContext.cs#L49).
- **Таблицы и поля.** `WorkoutSets` (`WorkoutSet` · `Id`, `WorkoutResultId`, `Repetitions`, `Weight`, `IsCompleted`), `WorkoutResults` (`WorkoutResult` · `Id`, `Repetitions`, `Weight`, `WorkoutId`, `ExerciseId`, `WorkoutSessionId`), `WorkoutSessions` (`WorkoutSession` · `Id`, `WorkoutId`, `Status`, `CompletionMode`), `Exercises` (`Exercise` · `Id`, `Name`, `Status`), `Workouts` (`Workout` · `Id`, `Date`, `Status`), `WorkoutPrograms` (`WorkoutProgram` · `Id`, `UserId`, `Name`, `Status`).
- **Операции LINQ, EF и сохранения.** `ToListAsync`, `ThenBy`, `OrderBy`, `Select`, `GroupBy`, `Count`, `Any`, `Max`, `Where`, `AsNoTracking`.
- **Явные ветки проверки.** `Unauthorized()`, `BadRequest("Дата начала позже даты окончания.")`.
- **Результат.** `Ok(await workoutStatistics.GetRecordsAsync(userId, from, to, ct))`. В коде видны статусы 200, 400, 401.

<a id="s158"></a>

#### S158 — Динамика отдельного упражнения

**Урок 8.2** · средняя · 4 ч на весь урок. **Входные знания.** Уроки 4.5, 7.3 и 8.1, SQL joins и агрегаты.

- **Вызов.** `GET /api/progress/exercises/{exerciseId:int}/trend` · `ProgressController.ExerciseTrend` · [исходник](../FitGy/Controllers/ProgressController.cs#L168) · доступ: вход.
- **Вход.** `int exerciseId`, `DateOnly from`, `DateOnly to`.
- **Именованные контракты.** [ExerciseDay](../FitGy/Services/WorkoutService/WorkoutStatisticsService.cs#L24), [CompletedSetRow](../FitGy/Services/WorkoutService/WorkoutStatisticsService.cs#L29).
- **Последовательность.** Применяет входные фильтры и правила видимости, затем материализует ответ. Точный состав проекции и сортировки разобран в указанном уроке.
- **Связанные вызовы.** [WorkoutStatisticsService.GetExerciseTrendAsync](../FitGy/Services/WorkoutService/WorkoutStatisticsService.cs#L98), [WorkoutStatisticsService.CompletedSets](../FitGy/Services/WorkoutService/WorkoutStatisticsService.cs#L106), [FitGyDbContext.WorkoutsForUser](../FitGy/Data/FitGyDbContext.cs#L49).
- **Методы контроллера.** `InvalidRange`.
- **Таблицы и поля.** `WorkoutSets` (`WorkoutSet` · `Id`, `WorkoutResultId`, `Repetitions`, `Weight`, `IsCompleted`), `WorkoutResults` (`WorkoutResult` · `Id`, `Repetitions`, `Weight`, `WorkoutId`, `ExerciseId`, `WorkoutSessionId`), `WorkoutSessions` (`WorkoutSession` · `Id`, `WorkoutId`, `Status`, `CompletionMode`), `Exercises` (`Exercise` · `Id`, `Name`, `Status`), `Workouts` (`Workout` · `Id`, `Date`, `Status`), `WorkoutPrograms` (`WorkoutProgram` · `Id`, `UserId`, `Name`, `Status`).
- **Операции LINQ, EF и сохранения.** `ToListAsync`, `Select`, `OrderBy`, `GroupBy`, `Max`, `AsNoTracking`, `Where`.
- **Явные ветки проверки.** `Unauthorized()`, `BadRequest("Укажите упражнение и период от 1 до 366 дней.")`.
- **Результат.** `Ok(await workoutStatistics.GetExerciseTrendAsync(userId, exerciseId, from, to, ct))`. В коде видны статусы 200, 400, 401.

<a id="s159"></a>

#### S159 — История и прогресс питания за период

**Урок 8.2** · средняя · 4 ч на весь урок. **Входные знания.** Уроки 4.5, 7.3 и 8.1, SQL joins и агрегаты.

- **Вызов.** `GET /api/progress/nutrition` · `ProgressController.Nutrition` · [исходник](../FitGy/Controllers/ProgressController.cs#L178) · доступ: вход.
- **Вход.** `DateOnly? from`, `DateOnly? to`.
- **Именованные контракты.** [Report](../FitGy/Services/NutritionService/NutritionProgressService.cs#L11), [DayReport](../FitGy/Services/NutritionService/NutritionProgressService.cs#L8), [NutritionValues](../FitGy/Services/NutritionService/RecipeNutritionService.cs#L149).
- **Последовательность.** Применяет входные фильтры и правила видимости, затем материализует ответ. Точный состав проекции и сортировки разобран в указанном уроке.
- **Связанные вызовы.** [NutritionProgressService.GetAsync](../FitGy/Services/NutritionService/NutritionProgressService.cs#L24), [MealSnapshotService.Sum](../FitGy/Services/NutritionService/MealSnapshotService.cs#L77).
- **Методы контроллера.** `InvalidRange`.
- **Таблицы и поля.** `Meals` (`Meal` · `Id`, `Date`, `ConsumptionStatus`, `MealPlanId`), `MealPlans` (`MealPlan` · `Id`, `DailyCalories`, `Proteins`, `Fats`, `Carbohydrates`, `Status`, `UserId`), `MealItems` (`MealItem` · `Id`, `Quantity`, `CaloriesPerPortion`, `ProteinsPerPortion`, `FatsPerPortion`, `CarbohydratesPerPortion`, `MealId`), `NutritionSettings` (`NutritionSettings` · `UserId`, `DailyCalories`, `Proteins`, `Fats`, `Carbohydrates`).
- **Операции LINQ, EF и сохранения.** `Where`, `AsNoTracking`, `ToListAsync`, `Select`, `Contains`, `SingleOrDefaultAsync`, `GroupBy`, `OrderBy`, `SelectMany`, `Count`, `Sum`.
- **Явные ветки проверки.** `Unauthorized()`, `BadRequest("Период должен составлять от 1 до 366 дней.")`.
- **Результат.** `Ok(await nutritionProgress.GetAsync(userId, start, end, ct))`. В коде видны статусы 200, 400, 401.

<a id="s160"></a>

#### S160 — Сводка для выбранной даты

**Урок 8.3** · средняя · 3 ч на весь урок. **Входные знания.** Уроки 8.1–8.2, проекции и даты.

- **Вызов.** `GET /api/dashboard` · `DashboardController.Today` · [исходник](../FitGy/Controllers/DashboardController.cs#L14) · доступ: вход.
- **Вход.** `DateOnly? date`.
- **Именованные контракты.** [Dashboard](../FitGy/Services/DashboardService.cs#L14), [WorkoutCard](../FitGy/Services/WorkoutService/WorkoutEditingService.cs#L12), [WeightCard](../FitGy/Services/DashboardService.cs#L10), [NutritionCard](../FitGy/Services/DashboardService.cs#L11), [Report](../FitGy/Services/NutritionService/NutritionProgressService.cs#L11), [DayReport](../FitGy/Services/NutritionService/NutritionProgressService.cs#L8), [NutritionValues](../FitGy/Services/NutritionService/RecipeNutritionService.cs#L149).
- **Последовательность.** Проверяет дату, затем объединяет данные программ, сессий, веса и питания.
- **Связанные вызовы.** [DashboardService.GetAsync](../FitGy/Services/DashboardService.cs#L19), [NutritionProgressService.GetAsync](../FitGy/Services/NutritionService/NutritionProgressService.cs#L24), [MealSnapshotService.Sum](../FitGy/Services/NutritionService/MealSnapshotService.cs#L77).
- **Таблицы и поля.** `WorkoutPrograms` (`WorkoutProgram` · `Id`, `UserId`, `Name`, `StartDate`, `EndDate`, `Status`, `IsArchived`), `Workouts` (`Workout` · `Id`, `Date`, `DurationMinutes`, `Status`, `WorkoutProgramId`), `WorkoutSessions` (`WorkoutSession` · `Id`, `WorkoutId`, `StartedAtUtc`, `Status`), `PlanWorkouts` (`PlanWorkout` · `Id`, `WorkoutId`), `BodyMeasurements` (`BodyMeasurement` · `Id`, `UserId`, `Date`, `WeightKg`), `NutritionSettings` (`NutritionSettings` · `UserId`, `DailyCalories`, `Proteins`, `Fats`, `Carbohydrates`), `Meals` (`Meal` · `Id`, `Date`, `ConsumptionStatus`, `MealPlanId`), `MealPlans` (`MealPlan` · `Id`, `DailyCalories`, `Proteins`, `Fats`, `Carbohydrates`, `StartDate`, `EndDate`, `Status`, `UserId`), `MealItems` (`MealItem` · `Id`, `Quantity`, `CaloriesPerPortion`, `ProteinsPerPortion`, `FatsPerPortion`, `CarbohydratesPerPortion`, `MealId`).
- **Операции LINQ, EF и сохранения.** `AnyAsync`, `AsNoTracking`, `ToListAsync`, `Any`, `Count`, `Select`, `ThenByDescending`, `OrderByDescending`, `Where`, `Contains`, `GroupBy`, `First`, `ToHashSet`, `Take`, `FirstOrDefault`, `FirstOrDefaultAsync`, `ThenBy`, `OrderBy`, `SingleOrDefaultAsync`, `SelectMany`, `Sum`.
- **Явные ветки проверки.** `Unauthorized()`, `BadRequest("Некорректная дата.")`.
- **Результат.** `Ok(await dashboard.GetAsync(userId, selected, ct))`. В коде видны статусы 200, 400, 401.

<a id="s161"></a>

#### S161 — Выполнение и чтение серверных тестов

**Урок 8.4** · высокая · 6 ч на весь урок. **Входные знания.** Все предыдущие уроки, NUnit, тестовые данные.

- **Точка входа.** [FitGy.Tests](../FitGy.Tests) · `NUnit → Test/TestCase, проверки формул, метаданных и регрессий` · внутренний запуск.
- **Разбор.** Алгоритм, данные, проверки, практический пример и вопросы приведены в уроке 8.4.

## 4. Программа занятий

В каждом уроке выполнить один и тот же цикл из 15 шагов. Для внутреннего алгоритма начать с его вызывающего метода, для участка без ввода-вывода сверить, где результаты сохраняет вызывающий код.

1. Объяснить назначение сценария одним-двумя предложениями.
2. Нарисовать общую схему от входа до ответа или сохранённого состояния.
3. Открыть исходные файлы по ссылкам и найти конкретные методы.
4. Прочитать действие контроллера либо программную точку входа.
5. Выписать входные параметры, DTO, значения по умолчанию и правила валидации.
6. Назвать внедрённые зависимости, их обязанности и время жизни.
7. Проследить вызовы сервисов и существенных вспомогательных методов.
8. Разобрать бизнес-правила, переходы состояний, формулы и ограничения алгоритма.
9. Найти поля моделей, которые читаются и изменяются.
10. Выписать таблицы, LINQ, границу запроса и границу транзакции.
11. Пройти конкретный пример с данными из урока или соответствующих тестов.
12. Воспроизвести по одному отказу валидации, доступа или конфликту, где применимо.
13. Ответить вслух на вопросы преподавателя из урока.
14. Проверить прогноз по коду, тесту или пошаговой отладке в учебном окружении.
15. Самостоятельно выполнить небольшое задание и сформулировать критерий проверки.

При работе с отладчиком ставить точки останова в контроллере и после LINQ-материализации, затем внутри алгоритма и перед commit. Сначала записать прогноз, затем сверить словарь/состояние/ответ. Код, открытый для разбора, заучивать не требуется.

### Этап 1. Фундамент (11 ч)

- **Цель.** Понимать путь HTTP-запроса, конфигурацию, EF-модель, ошибки и доступ.
- **Входные знания.** Фундамент C#, HTTP, JSON.
- **Последовательность.** 1.1 → 1.2 → 1.3.
- **Сценарии.** [S001](#s001), [S002](#s002), [S003](#s003), [S004](#s004), [S005](#s005), [S006](#s006).
- **Ожидаемый результат.** Мочь объяснить путь HTTP-запроса, конфигурацию, EF-модель, ошибки и доступ.
- [ ] **Критерий завершения.** Проследить один запрос до SQL, назвать источник конфигурации, объяснить разницу между фильтрацией владельца, CSRF и транзакционной блокировкой.

#### Урок 1.1. Запуск, конфигурация и маршрут запроса (3 ч, базовая)

**Предварительно.** Фундамент C#, HTTP, JSON. **Сценарии.** [S001](#s001), [S002](#s002), [S003](#s003).

**Исходники.** [Program.cs](../FitGy/Program.cs), [FitGy.csproj](../FitGy/FitGy.csproj), [FitGy.slnx](../FitGy.slnx), [appsettings.json](../FitGy/appsettings.json), [appsettings.Development.json](../FitGy/appsettings.Development.json), [launchSettings.json](../FitGy/Properties/launchSettings.json).

**1.1.1.** Прочитать top-level `Program.cs`: `CreateBuilder → AddDbContext(UseNpgsql(DefaultConnection)) → Configure<AccountEmailOptions> → AddIdentity → AddControllersWithViews → Build → middleware → MapControllers → Run`. Сопоставить scoped для контекста и большинства сервисов с singleton для вычислительных `MealPlanBuilder`, `WorkoutSchedulingService`, `WorkoutCalendarService`, `WorkoutProgressionRules`.

**1.1.2.** Разобрать очередность HTTPS, статической раздачи, маршрутизации, аутентификации и авторизации. `GET /account/{action}` возвращает файл для трёх разрешённых переходов по почтовым ссылкам, иначе 404. `GET /html/admin.html` отдельно проходит через `AdminController.Page` и роль Admin. Разобрать только выдачу файлов и MIME для GLB/GLTF.

**1.1.3.** В отладчике проследить вызов одного GET от сопоставления маршрута до `Ok`. Схематически показать, откуда читается `DefaultConnection`, какие ключи ожидает `AccountEmail` и где на результат влияет профиль запуска. Не использовать реальные пароли в примерах.

- **Контроль.** Чем регистрация зависимости отличается от вызова конструктора? Почему singleton не должен захватывать scoped-контекст? Где проверяется роль при выдаче страницы администратора?

- [ ] Урок 1.1 пройден после самостоятельного объяснения сценариев и сверки результата практики.

#### Урок 1.2. EF Core, PostgreSQL и миграции (5 ч, высокая)

**Предварительно.** Урок 1.1, SQL SELECT, PK/FK. **Сценарии.** [S004](#s004).

**Исходники.** [FitGyDbContext.cs](../FitGy/Data/FitGyDbContext.cs), [FitGyDbContextModelSnapshot.cs](../FitGy/Migrations/FitGyDbContextModelSnapshot.cs), [20261114183105_InitialCreate.cs](../FitGy/Migrations/20261114183105_InitialCreate.cs). Остальные файлы этой группы перечислены в матрице.

**1.2.1.** Изучить `FitGyDbContext.OnModelCreating`: сначала модель Identity, затем Fluent API домена. Проследить `DbSet` → CLR-тип → таблица → поля → FK. Отдельно найти `Equipment`, `AspNetUsers`, составные ключи связующих таблиц и `MuscleModelMapping.ObjectName`.

**1.2.2.** Сравнить три уровня целостности: DataAnnotations/валидация, Fluent API и проверка PostgreSQL. Объяснить `Restrict` для истории, `Cascade` для ингредиентов рецепта и строк шаблона, `IsUnique` для измерений/дат/подходов, условный индекс результата с `WorkoutSessionId IS NOT NULL` и составной FK результата к сессии конкретной тренировки.

**1.2.3.** Сопоставить `Up/Down` от `InitialCreate` и `AddAllModelsAndIdentity` до `RemoveRecipePlanningReview`. В середине посмотреть защиту истории, правку каталога, уникальность почты и перенос исторических ингредиентов. Сравнить актуальную модель с snapshot, а в миграциях искать отдельно DDL, преобразования данных и временные исторические структуры.

**1.2.4.** На примере чтения одного упражнения выписать `Where → Select → ToListAsync`. Для записи показать отличие трекинга, `SaveChangesAsync`, `ExecuteDeleteAsync` и параметризованного `ExecuteSqlInterpolatedAsync`. Не применять миграции в рамках изучения текущего снимка.

- **Контроль.** Что отличает обязательный FK от уникального FK? Какие таблицы участвуют в сохранении набора упражнений? Почему физическое состояние БД не выводится из списка миграций?

- [ ] Урок 1.2 пройден после самостоятельного объяснения сценариев и сверки результата практики.

#### Урок 1.3. DTO, модель состояния и защита записи (3 ч, средняя)

**Предварительно.** Уроки 1.1–1.2, claims и async. **Сценарии.** [S005](#s005), [S006](#s006).

**Исходники.** [MealAccess.cs](../FitGy/Data/MealAccess.cs), [WorkoutLocks.cs](../FitGy/Data/WorkoutLocks.cs), [AuthController.cs](../FitGy/Controllers/AuthController.cs). Остальные файлы этой группы перечислены в матрице.

**1.3.1.** Разложить ошибки по месту возникновения: model binding и `[ApiController]`, проверки тела, проверка владельца, бизнес-конфликт, ограничение PostgreSQL. Сравнить 400, 401, 403, 404, 409, 503, `CreatedAtAction` и `NoContent`.

**1.3.2.** Пройти `GetCsrfToken`, `GetAndStoreTokens`, глобальный `AutoValidateAntiforgeryTokenAttribute`, заголовок `X-CSRF-TOKEN`, cookie `FitGy.Csrf` и `Cache-Control: no-store`. Небезопасный HTTP-метод требует CSRF даже на открытом маршруте.

**1.3.3.** `MealAccess.Scope/VisibleTo` и `FitGyDbContext.WorkoutsForUser`: сравнить владельца, чужую запись и план без владельца. `LockMealAsync` использует advisory lock, `LockWorkoutAsync` и `LockSessionAsync` используют `FOR UPDATE` с проверкой владельца и порядком «тренировка → сессия». Транзакционные границы разобрать на конкретных сценариях ниже.

- **Практика.** Нарисовать таблицу из двух пользователей, одной их тренировки и трёх планов питания. Предсказать результаты каждой выборки. **Контроль.** Почему проверка сессии по её ID ещё не подтверждает право доступа?

- [ ] Урок 1.3 пройден после самостоятельного объяснения сценариев и сверки результата практики.

### Этап 2. Аккаунт и профиль (12 ч)

- **Цель.** Объяснять жизненный цикл аккаунта, права и разделение данных профиля.
- **Входные знания.** Урок 1.3, Identity и cookies.
- **Последовательность.** 2.1 → 2.2 → 2.3 → 2.4.
- **Сценарии.** [S007](#s007), [S008](#s008), [S009](#s009), [S010](#s010), [S011](#s011), [S012](#s012), [S013](#s013), [S014](#s014), [S015](#s015), [S016](#s016), [S017](#s017), [S018](#s018), [S019](#s019), [S020](#s020), [S021](#s021), [S022](#s022).
- **Ожидаемый результат.** Объяснять жизненный цикл аккаунта, права и разделение данных профиля.
- [ ] **Критерий завершения.** Воспроизвести цепочки входа и восстановления, объяснить сценарий отсутствующей роли Client и защиту чужого профиля.

#### Урок 2.1. Регистрация, вход, выход и текущая учётная запись (3 ч, базовая)

**Предварительно.** Урок 1.3, Identity и cookies. **Сценарии.** [S007](#s007), [S008](#s008), [S009](#s009), [S010](#s010).

**Исходники.** [AuthController.cs](../FitGy/Controllers/AuthController.cs), [AuthDtos.cs](../FitGy/DTOs/Account/AuthDtos.cs), [User.cs](../FitGy/Models/User.cs).

**2.1.1.** `Register`: обязательные строки → заполнение `User.FullName/BirthDate/Gender/UserName/Email` → `CreateAsync` → разбор ошибок Identity или 409 по `EmailIndex/UserNameIndex` → `AddToRoleAsync("Client")` → при неуспехе компенсирующий `DeleteAsync` и 500.

**2.1.2.** `Login`: `PasswordSignInAsync` с `isPersistent: false, lockoutOnFailure: true`; общий 401 при отказе. `Logout`: `SignOutAsync`. `Me`: имя, аутентификация, `IsInRole("Admin")` из principal. Сопоставить `AspNetUsers`, `AspNetUserRoles`, `AspNetRoles` с вызовами Identity.

- **Практика.** Проследить регистрацию и вход с тестовой учётной записью в отладчике. **Контроль.** Где сохраняется хеш пароля? Что произойдёт, если роль Client отсутствует? Почему регистрация и вход возвращают разные данные?

- [ ] Урок 2.1 пройден после самостоятельного объяснения сценариев и сверки результата практики.

#### Урок 2.2. Подтверждение почты, восстановление и смена адреса (4 ч, средняя)

**Предварительно.** Урок 2.1, токены, SMTP. **Сценарии.** [S011](#s011), [S012](#s012), [S013](#s013), [S014](#s014), [S015](#s015), [S016](#s016).

**Исходники.** [AccountRecoveryController.cs](../FitGy/Controllers/AccountRecoveryController.cs), [AccountRecoveryDtos.cs](../FitGy/DTOs/Account/AccountRecoveryDtos.cs), [AccountEmail.cs](../FitGy/Services/AccountEmail.cs), [AccountEmailTests.cs](../FitGy.Tests/AccountEmailTests.cs).

**2.2.1.** `RequestEmailConfirmation/ForgotPassword → SendIfEligibleAsync`: проверить `IsConfigured`, поиск по нормализованной почте через Identity, условия по `EmailConfirmed`, разные генераторы токенов, единый 202, обработку `SmtpException` и 503 при неполной конфигурации. `SendAsync/CreateLink` используют заданный HTTPS base URL и кодируют query.

**2.2.2.** `ConfirmEmail` обновляет подтверждение по токену. `ResetPassword` требует подтверждённую почту, обрабатывает невалидный токен отдельно от правил пароля, сбрасывает счётчик ошибок и временную блокировку. Блокировка с `MaxValue` сохраняется.

**2.2.3.** `RequestEmailChange`: авторизованный пользователь, свободный новый адрес, токен на этот адрес. `ChangeEmail`: `ChangeEmailAsync`, конфликт уникальности и `RefreshSignInAsync`. Оба успешных завершающих действия с адресом/паролем сверить по сигнатурам и HTTP-кодам в реестре.

- **Практика.** Сопоставить исходы для неизвестной, подтверждённой и неподтверждённой почты, проследить кодирование тестового токена. **Контроль.** Почему вход сам по себе может работать до подтверждения почты? Чем токен для смены почты отличается от CSRF?

- [ ] Урок 2.2 пройден после самостоятельного объяснения сценариев и сверки результата практики.

#### Урок 2.3. Профиль и персональные данные (3 ч, базовая)

**Предварительно.** Уроки 2.1–2.2, связи один-к-одному. **Сценарии.** [S017](#s017), [S018](#s018), [S019](#s019), [S020](#s020).

**Исходники.** [ProfileController.cs](../FitGy/Controllers/ProfileController.cs), [ProfileDtos.cs](../FitGy/DTOs/Account/ProfileDtos.cs), [ProfileUser.cs](../FitGy/Models/ProfileUser.cs), [CalorieCalculationService.cs](../FitGy/Services/NutritionService/CalorieCalculationService.cs).

**2.3.1.** `GetMyProfile` читает учётную запись, профиль и проекцию `NutritionSettings`, допускает пустой профиль и вычисляет возраст через `AgeOn`. Сравнить поля `User` и `ProfileUser`.

**2.3.2.** `CreateProfile/UpdateProfile`: цель, положительный рост/вес и 0–7 тренировок, проверка существования, `SaveChangesAsync`, отличие 201/200 и 404/409. `UpdatePersonalDetails` меняет имя, логин, дату рождения и пол через Identity и обновляет вход.

- **Практика.** Объяснить, почему изменение `ProfileUser.TrainingFrequency` не вытесняет сохранённое `TrainingSettings.DaysPerWeek` в расчёте нормы. **Контроль.** Где хранится пол? Можно ли считать строки профиля оценкой текущего прогресса веса?

- [ ] Урок 2.3 пройден после самостоятельного объяснения сценариев и сверки результата практики.

#### Урок 2.4. Администрирование пользователей (2 ч, средняя)

**Предварительно.** Уроки 2.1–2.2, LINQ-проекция. **Сценарии.** [S021](#s021), [S022](#s022).

**Исходники.** [AdminController.cs](../FitGy/Controllers/AdminController.cs), [AdminDtos.cs](../FitGy/DTOs/Admin/AdminDtos.cs), [User.cs](../FitGy/Models/User.cs).

**2.4.1.** `ListUsers`: поиск по нормализованным имени и почте, `Skip/Take(50)`, `CountAsync`, подзапрос ролей и вычисление действующей блокировки. `SetAccess`: запрет изменения себя и администратора, `LockoutEnd = MaxValue/null`, сброс счётчика и обновление security stamp. Проследить `AccessRequest`, `AspNetUsers`, `AspNetRoles`, `AspNetUserRoles`.

**2.4.2.** `Page`: роль Admin и защищённая выдача `Pages/admin.html` с `no-store`.

- **Контроль.** Как сброс пароля обрабатывает ручную блокировку? Присваивает ли endpoint роль? **Практика.** Написать таблицу ожидаемых статусов для своего аккаунта, другого Admin, Client и неизвестного ID.

- [ ] Урок 2.4 пройден после самостоятельного объяснения сценариев и сверки результата практики.

### Этап 3. Каталог питания и цели (14 ч)

- **Цель.** Пройти путь от состава и коэффициентов до нормы и сохранённой анкеты.
- **Входные знания.** Урок 1.2, фильтрация и CRUD.
- **Последовательность.** 3.1 → 3.2 → 3.3 → 3.4.
- **Сценарии.** [S023](#s023), [S024](#s024), [S025](#s025), [S026](#s026), [S027](#s027), [S028](#s028), [S029](#s029), [S030](#s030), [S031](#s031), [S032](#s032), [S033](#s033), [S034](#s034), [S035](#s035), [S036](#s036), [S037](#s037), [S038](#s038).
- **Ожидаемый результат.** Пройти путь от состава и коэффициентов до нормы и сохранённой анкеты.
- [ ] **Критерий завершения.** Вручную пересчитать КБЖУ по ингредиентам, объяснить частичный расчёт и получить норматив для заданных роста, веса, возраста и активности.

#### Урок 3.1. Продукты и административное ведение справочника (3 ч, базовая)

**Предварительно.** Урок 1.2, фильтрация и CRUD. **Сценарии.** [S023](#s023), [S024](#s024), [S025](#s025), [S026](#s026), [S027](#s027), [S028](#s028), [S029](#s029).

**Исходники.** [ProductFoodsController.cs](../FitGy/Controllers/NutritionController/ProductFoodsController.cs), [ProductFoodsDtos.cs](../FitGy/DTOs/Nutrition/ProductFoodsDtos.cs), [ProductFood.cs](../FitGy/Models/Nutrition/ProductFood.cs), [ProductUnitConversion.cs](../FitGy/Models/Nutrition/ProductUnitConversion.cs).

**3.1.1.** Прочитать поиск, список, категории, подсказки, карточку и различия доступа. Разобрать работу `Category`, нормализации поиска, сортировки и лимитов. Подсказки с коротким поиском дают пустой массив.

**3.1.2.** Проследить создание и изменение `ProductFood`, удаление с проверками `MealItems`, `RecipeIngredients`, массивов предпочтений/исключений `NutritionSettings` и перехватом нарушения FK. Наличие `ProductUnitConversion` влияет на удаление через `Restrict`.

- **Практика.** Для продукта в рецепте и продукта без связей предсказать результат удаления. **Контроль.** Почему запрос со списком продуктов и запрос подсказок имеют разные контракты?

- [ ] Урок 3.1 пройден после самостоятельного объяснения сценариев и сверки результата практики.

#### Урок 3.2. Рецепты, ингредиенты и привязка к продукту (3 ч, средняя)

**Предварительно.** Урок 3.1, nullable FK и проекции. **Сценарии.** [S030](#s030), [S031](#s031), [S032](#s032), [S033](#s033).

**Исходники.** [ReceptsController.cs](../FitGy/Controllers/NutritionController/ReceptsController.cs), [ReceptsDtos.cs](../FitGy/DTOs/Nutrition/ReceptsDtos.cs), [Recept.cs](../FitGy/Models/Nutrition/Recept.cs), [RecipeIngredient.cs](../FitGy/Models/Nutrition/RecipeIngredient.cs).

**3.2.1.** `GetRecepts/GetReceptById → ProjectRecepts`: пагинация, подзапрос ингредиентов по `ReceptId`, опциональный `ProductFoodId`, вывод исходных КБЖУ.

**3.2.2.** `UpdateRecept → ValidateRecipe/InvalidIngredients/FindIngredientProducts/BuildIngredients/ApplyRecipe`: различие `Ingredients = null` и пустого массива, проверка диапазона количества, замена строк `RemoveRange/AddRange` и один `SaveChangesAsync`. `DeleteRecept` защищает ссылки из `MealItems`, строки рецепта удаляются каскадно.

- **Практика.** На рецепте из трёх ингредиентов показать результат отсутствующего, пустого и изменённого списка. **Контроль.** Почему непривязанный ингредиент виден в карточке, но мешает планированию?

- [ ] Урок 3.2 пройден после самостоятельного объяснения сценариев и сверки результата практики.

#### Урок 3.3. Пересчёт ингредиентов и КБЖУ рецепта (4 ч, средняя)

**Предварительно.** Урок 3.2, decimal, левый JOIN. **Сценарии.** [S034](#s034), [S035](#s035).

**Исходники.** [ReceptsController.cs](../FitGy/Controllers/NutritionController/ReceptsController.cs), [RecipeNutritionService.cs](../FitGy/Services/NutritionService/RecipeNutritionService.cs), [IngredientWeightService.cs](../FitGy/Services/NutritionService/IngredientWeightService.cs), [IngredientWeightTests.cs](../FitGy.Tests/IngredientWeightTests.cs).

**3.3.1.** `GetRecipeNutrition → CalculateAsync(id) → LoadAsync → LoadIngredientsAsync → CalculateAsync(composition)`. Левый JOIN сохраняет строку без продукта. `NormalizeUnit` сопоставляет синонимы, для г/кг коэффициенты фиксированы, для прочих единиц берётся `GramsPerUnit` из `ProductUnitConversions` по паре продукт–единица. Проверить положительное количество, верхнюю границу, кеш на экземпляр сервиса.

**3.3.2.** Масса равна среднему концов пересчитанного диапазона. КБЖУ ингредиента равно значению на 100 г × граммы / 100. Суммы округляются до четырёх знаков. КБЖУ на порцию — до двух и только при `Complete` и положительных `Servings`. Сравнить `Partial/Unavailable`, причины пропусков, исходные данные и вычисленные поля.

- **Практика.** Для 100–200 г продукта с 160 ккал на 100 г получить 240 ккал, затем добавить ингредиент без известной массы и предсказать DTO. **Контроль.** Почему число порций рецепта и расчётная масса порции для меню могут расходиться?

- [ ] Урок 3.3 пройден после самостоятельного объяснения сценариев и сверки результата практики.

#### Урок 3.4. Настройки питания, суточная норма и БЖУ (4 ч, средняя)

**Предварительно.** Уроки 2.3 и 3.1, LINQ join, округление. **Сценарии.** [S036](#s036), [S037](#s037), [S038](#s038).

**Исходники.** [CaloriesController.cs](../FitGy/Controllers/NutritionController/CaloriesController.cs), [NutritionSettingsController.cs](../FitGy/Controllers/NutritionController/NutritionSettingsController.cs), [NutritionSettingsDtos.cs](../FitGy/DTOs/Nutrition/NutritionSettingsDtos.cs), [CalorieCalculationResult.cs](../FitGy/DTOs/Nutrition/CalorieCalculationResult.cs), [CalorieCalculationService.cs](../FitGy/Services/NutritionService/CalorieCalculationService.cs), [CalorieCalculationTests.cs](../FitGy.Tests/CalorieCalculationTests.cs), [NutritionSettings.cs](../FitGy/Models/Nutrition/NutritionSettings.cs).

**3.4.1.** `AgeOn` учитывает день рождения. `TryCalculate`: проверка цели, возраста 18–120, пола и физических параметров. `BMR = 10 × масса + 6,25 × рост − 5 × возраст + поправка` (+5 или −161). Частота берётся из анкеты при наличии, иначе из профиля. Коэффициенты 1,2 / 1,375 / 1,55 / 1,725 / 1,9 с явным уровнем активности или по частоте. Поддержание — округление произведения исходного BMR и коэффициента. Затем множитель 0,85 / 1 / 1,10 и новое округление. Граммы — 25%/4, 30%/9, 45%/4 от суточной нормы с округлением.

**3.4.2.** `CaloriesController.Calculate` читает профиль с пользователем и анкету, возвращает расчёт без записи. `NutritionSettingsController.Save` валидирует предпочтённые/исключённые ID, исключает пересечение, проверяет каталог и делает PostgreSQL `INSERT ... ON CONFLICT ("UserId") DO UPDATE`. `Get → ToResponse` возвращает ранее сохранённые цели и `CalculatedTime`.

- **Практика.** Вручную вычислить рацион для мужчины 30 лет, 80 кг, 180 см, 3 дня тренировок и цели maintenance. Сверить порядок округления для loss. **Контроль.** Почему генерация меню пересчитывает сохранённую цель заново?

- [ ] Урок 3.4 пройден после самостоятельного объяснения сценариев и сверки результата практики.

### Этап 4. Персональное питание (24 ч)

- **Цель.** Проследить выбор меню, запись снимков, изменения и отчётность.
- **Входные знания.** Уроки 3.2–3.4, HashSet и lookup.
- **Последовательность.** 4.1 → 4.2 → 4.3 → 4.4 → 4.5.
- **Сценарии.** [S039](#s039), [S040](#s040), [S041](#s041), [S042](#s042), [S043](#s043), [S044](#s044), [S045](#s045), [S046](#s046), [S047](#s047), [S048](#s048), [S049](#s049), [S050](#s050), [S051](#s051), [S052](#s052), [S053](#s053), [S054](#s054), [S055](#s055), [S056](#s056), [S057](#s057), [S058](#s058), [S059](#s059), [S060](#s060), [S061](#s061).
- **Ожидаемый результат.** Проследить выбор меню, запись снимков, изменения и отчётность.
- [ ] **Критерий завершения.** Предсказать результат фильтра и нескольких итераций подбора, объяснить возврат повторного плана, конфликт отмеченного дня и список покупок.

#### Урок 4.1. Пригодность рецептов для персонального плана (4 ч, средняя)

**Предварительно.** Уроки 3.2–3.4, HashSet и lookup. **Сценарии.** [S039](#s039).

**Исходники.** [MealPlanGenerationController.cs](../FitGy/Controllers/NutritionController/MealPlanGenerationController.cs), [RecipePlanningService.cs](../FitGy/Services/NutritionService/RecipePlanningService.cs), [DishClassification.cs](../FitGy/Services/NutritionService/DishClassification.cs), [RecipePlanningTests.cs](../FitGy.Tests/RecipePlanningTests.cs), [CatalogPreparationTests.cs](../FitGy.Tests/CatalogPreparationTests.cs).

**4.1.1.** `GetCandidates → GetCandidatesAsync/GetCandidateAsync`: пакетно загрузить каталог и состав, отдельно вычислить КБЖУ, сопоставить `PlanningRecipe` и `PlanningIngredient`. `Allows` требует состав и все сопоставленные ID, исключённые продукты отклоняются.

**4.1.2.** `DishClassification.Kind/MealTypes/Role` переводит категорию и название в тип блюда и допустимые приёмы. `Prepare` требует полный положительный расчёт, совпадение весов и состава, масштабирует суммарную массу на 350/250/150 г по допустимым слотам. `LoadTeaAsync` строит напиток из карточки продукта с отрицательным псевдо-ID, 250 г и проверкой исключений.

- **Практика.** Проследить суп из сырого состава в расчётную порцию 350 г и проверить вариант с исключённым продуктом. **Контроль.** Когда классификатор пропускает рецепт из расчёта? Что записывается вместо `ReceptId` для чая?

- [ ] Урок 4.1 пройден после самостоятельного объяснения сценариев и сверки результата практики.

#### Урок 4.2. Подбор меню и порций (7 ч, высокая)

**Предварительно.** Урок 4.1, LINQ группировка и функции оценки. **Сценарии.** [S040](#s040).

**Исходники.** [MealPlanBuilder.cs](../FitGy/Services/NutritionService/MealPlanBuilder.cs), [MealPlanGenerationTests.cs](../FitGy.Tests/MealPlanGenerationTests.cs), [BalancedMenuTests.cs](../FitGy.Tests/BalancedMenuTests.cs), [CompositeMealTests.cs](../FitGy.Tests/CompositeMealTests.cs).

**4.2.1.** `Build/Slots`: 3 слота 30/40/30% либо 4 слота 27/36/12/25%; построить пулы без напитков и остановиться с `MissingMealTypes` при пустом слоте. На каждом слоте цель — остаток дневных КБЖУ × доля слота / сумма оставшихся долей.

**4.2.2.** `Components/Kind`: разложить приём на компоненты, изучить циклы по дням, обед с десертом при пороге и fallback при пустых предложенных категориях. `SelectDrink`: ≤60 ккал на порцию и отдельное ранжирование.

**4.2.3.** `Diverse/PreferenceCost`: сначала кандидаты без недавних повторов (интервал ≥3 дня и меньше двух попаданий за последние 7), либо минимальная частота. Стоимость = число использований × 0,025 − до трёх совпадений предпочтений × 0,015.

**4.2.4.** `Portions/Distance/Delta/ChooseMenu`: размеры зависят от вида, fallback 0,5–2 порции с шагом 0,25. Расстояние — сумма нормированных абсолютных отклонений с весами 5/2/1/1. На компонент оставить 12 рецептов и до 3 порций каждого, после расширения оставить 12 частичных меню, запретить повтор рецепта внутри меню, применить fallback из одного блюда при отсутствии вариантов.

**4.2.5.** `ImproveDay/Scale/Add/Subtract`: четыре прохода по заменам размеров, изменять только блюда при улучшении метрики и допустимых 6–48% дневных ккал на приём. Проверить предупреждения `GetBalanceWarnings` в следующем уроке.

- **Практика.** Вручную ранжировать два меню, затем объяснить расхождение при ограниченном каталоге. **Контроль.** Что делает поиск ограниченным? Могут ли лучшие порции изолированного приёма ухудшить цель на весь день?

- [ ] Урок 4.2 пройден после самостоятельного объяснения сценариев и сверки результата практики.

#### Урок 4.3. Генерация, идемпотентность и чтение плана (5 ч, высокая)

**Предварительно.** Уроки 4.1–4.2 и транзакции. **Сценарии.** [S041](#s041), [S042](#s042), [S043](#s043), [S044](#s044), [S045](#s045), [S046](#s046).

**Исходники.** [MealPlanGenerationController.cs](../FitGy/Controllers/NutritionController/MealPlanGenerationController.cs), [MealPlansController.cs](../FitGy/Controllers/NutritionController/MealPlansController.cs), [MealPlanGenerationRequest.cs](../FitGy/DTOs/Nutrition/MealPlanGenerationRequest.cs), [MealPlanDaysResponse.cs](../FitGy/DTOs/Nutrition/MealPlanDaysResponse.cs), [MealPlanResponseService.cs](../FitGy/Services/NutritionService/MealPlanResponseService.cs), [MealSnapshotService.cs](../FitGy/Services/NutritionService/MealSnapshotService.cs), [MealSnapshotHydrator.cs](../FitGy/Services/NutritionService/MealSnapshotHydrator.cs), [MealAccess.cs](../FitGy/Data/MealAccess.cs), [MealPlan.cs](../FitGy/Models/Nutrition/MealPlan.cs), [MealItem.cs](../FitGy/Models/Nutrition/MealItem.cs), [Meal.cs](../FitGy/Models/Nutrition/Meal.cs).

**4.3.1.** `Generate`: 7/14/28 дней, допустимая дата, сохранённые настройки и согласованная цель → новый расчёт → SHA-256 от JSON параметров → advisory lock на пользователя → проверка `(UserId,GenerationKey)` → при совпадении `GetDays`, иначе расчёт меню.

**4.3.2.** Пересечение периодов: блокировка старых строк `Meals`, запрет замены отмеченной истории, удаление старых ингредиентов/блюд/приёмов с начала нового периода, удаление или сокращение старого плана и сброс ключа.

**4.3.3.** `SaveChangesAsync` сохраняет `MealPlan → Meal → MealItem → MealItemIngredient` в одной транзакции. `Apply/CreateSnapshot/AddIngredients` фиксируют наименование, массу и КБЖУ; `GetDays → LoadPlanItemsAsync/HydrateItemsAsync → From/ToDish/GetBalanceWarnings` строит иерархию и предупреждения, обрабатывает старые строки.

**4.3.4.** Сравнить лёгкие `GetMealPlans/GetMealPlanById` с полным представлением `GetDays`. `DeleteMealPlan` ограничен Admin, видимостью и отсутствием приёмов.

- **Практика.** Пройти повтор запроса с тем же ключом и затем с пересечением отмеченного дня. **Контроль.** Чем хеш идемпотентности отличается от уникального индекса? Какие поля нужны для сохранения исторических КБЖУ?

- [ ] Урок 4.3 пройден после самостоятельного объяснения сценариев и сверки результата практики.

#### Урок 4.4. Редактирование содержимого и отметки приёма (5 ч, высокая)

**Предварительно.** Урок 4.3, транзакции и статусы. **Сценарии.** [S047](#s047), [S048](#s048), [S049](#s049), [S050](#s050), [S051](#s051), [S052](#s052), [S053](#s053), [S054](#s054), [S055](#s055), [S056](#s056), [S057](#s057), [S058](#s058).

**Исходники.** [NutritionController.cs](../FitGy/Controllers/NutritionController/NutritionController.cs), [MealItemsController.cs](../FitGy/Controllers/NutritionController/MealItemsController.cs), [NutritionDtos.cs](../FitGy/DTOs/Nutrition/NutritionDtos.cs), [MealItemsDtos.cs](../FitGy/DTOs/Nutrition/MealItemsDtos.cs), [MealSnapshotService.cs](../FitGy/Services/NutritionService/MealSnapshotService.cs), [MealSnapshotHydrator.cs](../FitGy/Services/NutritionService/MealSnapshotHydrator.cs), [MealAccess.cs](../FitGy/Data/MealAccess.cs).

**4.4.1.** `EditItem → EditMeal`: фильтруем владельца, берём блокировку приёма в транзакции, читаем статус, сохраняем только при ответе 2xx. `SetStatus` разрешает planned/eaten/skipped, меняет `MarkedTime` при переходе. Изучить взаимодействие со снятием отметки.

**4.4.2.** `SetPortions/SetWeight` проверяют тип записи и обновляют `Quantity`. `SetIngredients` использует допущенные продукты, группирует повторы по ID и пересчитывает снимок. `Replace` поддерживает явный ID или автоматическую замену по типу слота, роли и близости КБЖУ. `Add/Delete` меняют набор записей под той же блокировкой.

**4.4.3.** Сравнить с `MealItemsController`: чтение видимых строк, административный CRUD с проверкой ровно одной ссылки продукт/рецепт, блокировка при переносе между приёмами, повторное чтение и сброс снимка при смене источника.

- **Практика.** 1,5 порции → съедено → попытка заменить блюдо → снятие отметки → пересчёт. **Контроль.** Почему у прямого продукта `Quantity` выражается в граммах? Что даёт повторная проверка родителя после блокировки?

- [ ] Урок 4.4 пройден после самостоятельного объяснения сценариев и сверки результата практики.

#### Урок 4.5. Покупки, CSV и отчёт по плану (3 ч, средняя)

**Предварительно.** Урок 4.4, группировки и nullable значения. **Сценарии.** [S059](#s059), [S060](#s060), [S061](#s061).

**Исходники.** [NutritionController.cs](../FitGy/Controllers/NutritionController/NutritionController.cs), [NutritionReportService.cs](../FitGy/Services/NutritionService/NutritionReportService.cs), [MealSnapshotHydrator.cs](../FitGy/Services/NutritionService/MealSnapshotHydrator.cs), [NutritionWorkflowTests.cs](../FitGy.Tests/NutritionWorkflowTests.cs).

**4.5.1.** `LoadPlan → LoadPlanItemsAsync → Shopping` группирует по `ProductId`, суммирует `GramsPerPortion × Quantity`, сортирует по имени. Отметки приёмов на покупки не влияют. Неопределённый состав попадает в `UnresolvedItemIds`.

**4.5.2.** `DownloadShopping → Csv`: при неопределённом составе 409, иначе файл в UTF-8 с BOM; кавычки удваиваются, потенциальные формулы экранируются, числовой формат invariant. `Statistics` считает отметки, плановые и съеденные итоги, `Sum` распространяет неизвестность.

- **Практика.** Сложить 120 г × 1,5 и 50 г × 2 одного продукта; показать, как изменится список и отчёт при `skipped`. **Контроль.** Почему неизвестное значение нельзя заменить нулём?

- [ ] Урок 4.5 пройден после самостоятельного объяснения сценариев и сверки результата практики.

### Этап 5. Тренировочный фундамент (15 ч)

- **Цель.** Понять каталог, анкету, календарь и ручную структуру программ.
- **Входные знания.** Уроки 1.2–1.3, связи многие-ко-многим.
- **Последовательность.** 5.1 → 5.2 → 5.3 → 5.4.
- **Сценарии.** [S062](#s062), [S063](#s063), [S064](#s064), [S065](#s065), [S066](#s066), [S067](#s067), [S068](#s068), [S069](#s069), [S070](#s070), [S071](#s071), [S072](#s072), [S073](#s073), [S074](#s074), [S075](#s075), [S076](#s076), [S077](#s077), [S078](#s078), [S079](#s079), [S080](#s080), [S081](#s081), [S082](#s082), [S083](#s083), [S084](#s084), [S085](#s085), [S086](#s086), [S087](#s087), [S088](#s088), [S089](#s089), [S090](#s090), [S091](#s091), [S092](#s092), [S093](#s093), [S094](#s094), [S095](#s095), [S096](#s096), [S097](#s097), [S098](#s098), [S099](#s099), [S100](#s100), [S101](#s101), [S102](#s102), [S103](#s103), [S104](#s104), [S105](#s105).
- **Ожидаемый результат.** Понять каталог, анкету, календарь и ручную структуру программ.
- [ ] **Критерий завершения.** Объяснить ключи упражнение–мышца и упражнение–оборудование, построить календарь и показать, где запрещаются конфликтующие записи.

#### Урок 5.1. Мышечные группы, мышцы, оборудование и упражнения (4 ч, базовая)

**Предварительно.** Уроки 1.2–1.3, связи многие-ко-многим. **Сценарии.** [S062](#s062), [S063](#s063), [S064](#s064), [S065](#s065), [S066](#s066), [S067](#s067), [S068](#s068), [S069](#s069), [S070](#s070), [S071](#s071), [S072](#s072), [S073](#s073), [S074](#s074), [S075](#s075), [S076](#s076), [S077](#s077), [S078](#s078), [S079](#s079), [S080](#s080), [S081](#s081).

**Исходники.** [MuscleGroupsController.cs](../FitGy/Controllers/WorkoutController/MuscleGroupsController.cs), [MusclesController.cs](../FitGy/Controllers/WorkoutController/MusclesController.cs), [EquipmentsController.cs](../FitGy/Controllers/WorkoutController/EquipmentsController.cs), [ExercisesController.cs](../FitGy/Controllers/WorkoutController/ExercisesController.cs), [MuscleGroupsDtos.cs](../FitGy/DTOs/Workout/MuscleGroupsDtos.cs), [MusclesDtos.cs](../FitGy/DTOs/Workout/MusclesDtos.cs), [EquipmentsDtos.cs](../FitGy/DTOs/Workout/EquipmentsDtos.cs), [ExercisesDtos.cs](../FitGy/DTOs/Workout/ExercisesDtos.cs), [Equipment.cs](../FitGy/Models/Workout/Equipment.cs), [Exercise.cs](../FitGy/Models/Workout/Exercise.cs), [ExerciseEquipment.cs](../FitGy/Models/Workout/ExerciseEquipment.cs), [ExerciseMuscle.cs](../FitGy/Models/Workout/ExerciseMuscle.cs), [Muscle.cs](../FitGy/Models/Workout/Muscle.cs), [MuscleGroup.cs](../FitGy/Models/Workout/MuscleGroup.cs).

**5.1.1.** Сопоставить чтение публичных справочников и изменения Admin. Разобрать проверки имён, диапазоны и нормализацию в каждом контроллере по реестру. Особое внимание уделить связанным упражнениям, мышцам, привязкам 3D и пользовательским настройкам при удалении.

**5.1.2.** В `ExercisesController` проследить `CreateExercise/UpdateExercise` через входной DTO, проверки ID, запись основного упражнения и обновление связующих строк. `ExerciseMuscle.IsPrimary` относится к связи. `DeleteExercise` сверяет ссылки на планы, результаты и шаблоны.

- **Практика.** Нарисовать две связи по мышцам и одну по оборудованию. Предсказать, что останется при попытке удалить справочную запись. **Контроль.** Зачем на `ExerciseMuscles` составной ключ?

- [ ] Урок 5.1 пройден после самостоятельного объяснения сценариев и сверки результата практики.

#### Урок 5.2. Поиск упражнений и серверный каталог объектов тела (3 ч, средняя)

**Предварительно.** Урок 5.1, фильтры и файловый ввод. **Сценарии.** [S082](#s082), [S083](#s083), [S084](#s084), [S085](#s085), [S086](#s086).

**Исходники.** [ExerciseLibraryController.cs](../FitGy/Controllers/WorkoutController/ExerciseLibraryController.cs), [MuscleModelController.cs](../FitGy/Controllers/WorkoutController/MuscleModelController.cs), [MuscleModelCatalog.cs](../FitGy/Data/MuscleModelCatalog.cs), [MuscleModelDtos.cs](../FitGy/DTOs/Workout/MuscleModelDtos.cs), [MuscleModelMapping.cs](../FitGy/Models/Workout/MuscleModelMapping.cs), [muscle-model.json](../FitGy/wwwroot/data/muscle-model.json).

**5.2.1.** `Search/GetByMuscle`: активные упражнения, поиск с нормализацией «ё», фильтры оборудования, мышцы, группы, сложности и `primaryOnly`. Проверить проекции связей и лимит.

**5.2.2.** `LoadCatalogAsync → MuscleModelCatalog.LoadAsync`: сервер читает JSON из web root. `GetCatalog` накладывает маппинг, `GetObject` соединяет маппинг, мышцу, группу и активные упражнения, `SaveMapping` добавляет, меняет или убирает строку по имени объекта. Разобрать разные исходы неизвестного и известного, но непривязанного объекта.

- **Практика.** Проследить один `ObjectName` из JSON до строки `MuscleModelMappings` и карточки упражнения. **Контроль.** Где хранится описание объекта и где хранится выбранная администратором мышца?

- [ ] Урок 5.2 пройден после самостоятельного объяснения сценариев и сверки результата практики.

#### Урок 5.3. Тренировочная анкета и календарь (3 ч, средняя)

**Предварительно.** Урок 5.1, DateOnly и массивы PostgreSQL. **Сценарии.** [S087](#s087), [S088](#s088), [S089](#s089), [S090](#s090).

**Исходники.** [TrainingSettingsController.cs](../FitGy/Controllers/WorkoutController/TrainingSettingsController.cs), [WorkoutCalendarController.cs](../FitGy/Controllers/WorkoutController/WorkoutCalendarController.cs), [TrainingSettingsDtos.cs](../FitGy/DTOs/Workout/TrainingSettingsDtos.cs), [TrainingSettings.cs](../FitGy/Models/Workout/TrainingSettings.cs), [WorkoutSchedulingService.cs](../FitGy/Services/WorkoutService/WorkoutSchedulingService.cs), [WorkoutCalendarService.cs](../FitGy/Services/WorkoutService/WorkoutCalendarService.cs).

**5.3.1.** `Save → ToResponse`: нормализация места, целей, уровней, проверка частоты 1–7, длительности 15–180 минут, уникальных ISO-дней, существующего оборудования и текстовых ограничений. PostgreSQL UPSERT по `UserId`, чтение сохранённой строки. `Get` даёт 404, если анкеты нет.

**5.3.2.** `Schedule/IsValidStartDate/IsoDayOfWeek/IsSupportedProgramPeriod`: целые недели 1–8, воскресенье = 7, формирование дат от указанного начала. `Preview → Build` размечает тренировки и отдых. `Program → FromSavedProgram` проверяет владельца и накладывает состояния сессий, исторических результатов и пропусков на копию прочитанных строк.

- **Практика.** Составить даты для двух недель с началом в среду и выбранными понедельником/воскресеньем. **Контроль.** Где заканчивается календарный предпросмотр и начинается подбор упражнений?

- [ ] Урок 5.3 пройден после самостоятельного объяснения сценариев и сверки результата практики.

#### Урок 5.4. Ручные программы, тренировки и строки плана (5 ч, высокая)

**Предварительно.** Уроки 5.1–5.3, даты, транзакции. **Сценарии.** [S091](#s091), [S092](#s092), [S093](#s093), [S094](#s094), [S095](#s095), [S096](#s096), [S097](#s097), [S098](#s098), [S099](#s099), [S100](#s100), [S101](#s101), [S102](#s102), [S103](#s103), [S104](#s104), [S105](#s105).

**Исходники.** [WorkoutProgramsController.cs](../FitGy/Controllers/WorkoutController/WorkoutProgramsController.cs), [WorkoutsController.cs](../FitGy/Controllers/WorkoutController/WorkoutsController.cs), [PlanWorkoutsController.cs](../FitGy/Controllers/WorkoutController/PlanWorkoutsController.cs), [WorkoutProgramPeriod.cs](../FitGy/Services/WorkoutService/WorkoutProgramPeriod.cs), [WorkoutProgramsDtos.cs](../FitGy/DTOs/Workout/WorkoutProgramsDtos.cs), [WorkoutsDtos.cs](../FitGy/DTOs/Workout/WorkoutsDtos.cs), [PlanWorkoutsDtos.cs](../FitGy/DTOs/Workout/PlanWorkoutsDtos.cs), [WorkoutProgram.cs](../FitGy/Models/Workout/WorkoutProgram.cs), [Workout.cs](../FitGy/Models/Workout/Workout.cs), [PlanWorkout.cs](../FitGy/Models/Workout/PlanWorkout.cs).

**5.4.1.** `WorkoutProgramsController`: проекции, создание/изменение под advisory lock пользователя, проверка пересечения активных периодов, ограничения архивирования и защита связанных тренировок. Сверить отдельные ветки сохранения и удаления.

**5.4.2.** `WorkoutsController`: чтение по владельцу, родительский период, уникальность даты в программе, блокировка родителя и тренировки при записи, ограничения для архива и истории.

**5.4.3.** `PlanWorkoutsController`: CRUD строк с ID упражнения и тренировки, параметры подходов, повторов, веса, порядка и отдыха. Проследить дубликаты упражнения и порядка, проверку истории и ветку переноса между тренировками. Сравнить по реестру доступные операции и различия с `WorkoutEditingService`.

- **Практика.** Составить запросы на занятой день, тренировку с сохранённой сессией и строку с совпадающим порядком. **Контроль.** Какой инвариант защищает advisory lock и какой обеспечивает уникальный индекс?

- [ ] Урок 5.4 пройден после самостоятельного объяснения сценариев и сверки результата практики.

### Этап 6. Построение и редактирование тренировок (22 ч)

- **Цель.** Научиться читать подбор, дозирование, генерацию, переносы и шаблоны.
- **Входные знания.** Уроки 5.1–5.3, lookup и множества.
- **Последовательность.** 6.1 → 6.2 → 6.3 → 6.4 → 6.5.
- **Сценарии.** [S106](#s106), [S107](#s107), [S108](#s108), [S109](#s109), [S110](#s110), [S111](#s111), [S112](#s112), [S113](#s113), [S114](#s114), [S115](#s115), [S116](#s116), [S117](#s117), [S118](#s118), [S119](#s119), [S120](#s120), [S121](#s121), [S122](#s122), [S123](#s123), [S124](#s124), [S125](#s125), [S126](#s126), [S127](#s127).
- **Ожидаемый результат.** Научиться читать подбор, дозирование, генерацию, переносы и шаблоны.
- [ ] **Критерий завершения.** Вручную провести два упражнения через отбор и предписание, объяснить токен, проверить перенос и применение шаблона.

#### Урок 6.1. Отбор упражнений для генератора (4 ч, средняя)

**Предварительно.** Уроки 5.1–5.3, lookup и множества. **Сценарии.** [S106](#s106).

**Исходники.** [ExerciseSelectionService.cs](../FitGy/Services/WorkoutService/ExerciseSelectionService.cs), [WorkoutGenerationController.cs](../FitGy/Controllers/WorkoutController/WorkoutGenerationController.cs), [WorkoutGenerationService.cs](../FitGy/Services/WorkoutService/WorkoutGenerationService.cs).

**6.1.1.** `PreviewAsync → GetCandidatesAsync`: `Level/Normalize/ReadExclusions` для требований, поиск исключений среди активных, пакетные выборки `Exercises`, `ExerciseEquipments`, `ExerciseMuscles`, `Muscles`, `MuscleGroups` и `Equipment`.

**6.1.2.** `HasEquipment/NeedsBench/GetGroups/Classify/CanonicalName`: проверка всех требуемых ID, отдельная скамья по имени, максимум сложности, первичная группа, паттерн по карточке, устранение дублей по каноническому имени. Для тяг отдельно проследить нормализацию основной группы «Спина» и вторичных групп.

- **Практика.** Провести через фильтры упражнение со скамьёй, упражнение с собственным весом и неизвестное исключение. **Контроль.** Почему свободный текст ограничений может остановить автогенерацию?

- [ ] Урок 6.1 пройден после самостоятельного объяснения сценариев и сверки результата практики.

#### Урок 6.2. Схема программы, подбор по слотам и дозирование (6 ч, высокая)

**Предварительно.** Урок 6.1, сортировка и жадный выбор. **Сценарии.** [S107](#s107).

**Исходники.** [WorkoutPlanBuilder.cs](../FitGy/Services/WorkoutService/WorkoutPlanBuilder.cs), [WorkoutProgressionRules.cs](../FitGy/Services/WorkoutService/WorkoutProgressionRules.cs), [ExerciseSelectionService.cs](../FitGy/Services/WorkoutService/ExerciseSelectionService.cs), [WorkoutGenerationService.cs](../FitGy/Services/WorkoutService/WorkoutGenerationService.cs).

**6.2.1.** `Build → BuildScheme/UpperLower/PushPullLegs/Previous/Next/Title`: опции auto/full-body/upper-lower/push-pull-legs, дни подряд, восстановительные дни, возможность жимов/тяг/ног. Проследить первые даты и повторение шаблонов по ISO-дням.

**6.2.2.** `Slots → SelectExercises`: порядок приоритетных движений, допустимые упражнения для лёгкого дня, лимит 3/6/8, бюджет времени, лимиты 8/15/18 прямых подходов на первичную группу, затем сортировка по паттерну, использованию, внешней нагрузке, сложности и ID. Разобрать выбор варианта и обновление `uses/volume`.

**6.2.3.** `WorkoutProgressionRules.For → Exercise/EstimateSeconds/WarmupMinutes`: обычные и короткие сессии, базовые и изолирующие движения, интенсивность из цели и уровня, отдых, RIR, разгрузка на последней неделе. Лёгкий режим: 1×8–12, 60 секунд, RIR 4. Оценка упражнения в секундах равна 60 + подходы × верхняя граница повторов × 3 × (2 для одностороннего или 1 для двустороннего) + (подходы − 1) × отдых. Объём для отбора накапливает целые подходы для основных групп и по 0,5 для вторичных.

**6.2.4.** `Warnings/CountVolume`: объяснить диагностические предупреждения и группировку объёма по неделям на прямые/косвенные подходы и число экспозиций. Различать предписание генератора и фактические записи.

- **Практика.** Вручную выбрать первые два упражнения для дня «Верх» с 25 минутами и неполным инвентарём. **Контроль.** Что меняется от `variant` и `deload`? Почему у сгенерированного упражнения может быть `Weight = null`?

- [ ] Урок 6.2 пройден после самостоятельного объяснения сценариев и сверки результата практики.

#### Урок 6.3. Предпросмотр и атомарное сохранение программы (3 ч, высокая)

**Предварительно.** Уроки 6.1–6.2, SHA-256 и транзакции. **Сценарии.** [S108](#s108), [S109](#s109).

**Исходники.** [WorkoutGenerationController.cs](../FitGy/Controllers/WorkoutController/WorkoutGenerationController.cs), [WorkoutGenerationService.cs](../FitGy/Services/WorkoutService/WorkoutGenerationService.cs), [WorkoutGenerationDtos.cs](../FitGy/DTOs/Workout/WorkoutGenerationDtos.cs), [WorkoutProgramPeriod.cs](../FitGy/Services/WorkoutService/WorkoutProgramPeriod.cs).

**6.3.1.** `Preview/Generate → Valid/SupportsScheme`: дата, 1–8 недель, неотрицательный вариант, проверка разгрузки и 64-символьного предоставленного токена. `PreviewAsync` строит результат, сериализует его и вычисляет SHA-256.

**6.3.2.** `GenerateAsync`: транзакция, `WorkoutProgramPeriod.LockAsync`, заново рассчитанный предпросмотр, конфликт устаревшего необязательного токена и перекрытия дат, последовательное сохранение `WorkoutProgram → Workout → PlanWorkout`, только тренировочные дни, 201 с адресом программы.

- **Практика.** Сравнить два последовательных сохранения одного периода и старый токен после правки анкеты. **Контроль.** Чем отпечаток актуальности программы отличается от идемпотентного ответа плана питания?

- [ ] Урок 6.3 пройден после самостоятельного объяснения сценариев и сверки результата практики.

#### Урок 6.4. Редактирование тренировки и перенос пропущенных занятий (5 ч, высокая)

**Предварительно.** Уроки 5.4 и 6.1, хранимые статусы. **Сценарии.** [S110](#s110), [S111](#s111), [S112](#s112), [S113](#s113), [S114](#s114), [S115](#s115), [S116](#s116), [S117](#s117), [S118](#s118), [S119](#s119), [S120](#s120).

**Исходники.** [WorkoutEditingController.cs](../FitGy/Controllers/WorkoutController/WorkoutEditingController.cs), [WorkoutEditingService.cs](../FitGy/Services/WorkoutService/WorkoutEditingService.cs), [WorkoutGuidanceController.cs](../FitGy/Controllers/WorkoutController/WorkoutGuidanceController.cs), [WorkoutRecoveryService.cs](../FitGy/Services/WorkoutService/WorkoutRecoveryService.cs), [WorkoutGuidanceDtos.cs](../FitGy/DTOs/Workout/WorkoutGuidanceDtos.cs), [WorkoutLocks.cs](../FitGy/Data/WorkoutLocks.cs).

**6.4.1.** `GetCardAsync` собирает тренировку, состояние редактируемости и план; `GetAlternativesAsync` фильтрует доступность/инвентарь, исключения и совпадения основных мышц и сортирует альтернативы. `LockEditableWorkoutAsync/HasStartedAsync` защищают записи с сессией или результатом.

**6.4.2.** `ReplaceExerciseAsync/AddExerciseAsync/RemoveExerciseAsync` проверяют совместимость, дубли и минимальный состав. `ChangeLoadAsync` валидирует диапазон, RIR, вес, отдых и заметки. `ReorderAsync` требует полный набор актуальных ID и сохраняет порядок в два шага через временное смещение.

**6.4.3.** `RescheduleAsync/SetSkippedAsync`: транзакция, доступный день внутри периода, сброс `Skipped` при переносе. `GetMissedAsync` ищет пропущенные/прошедшие незапущенные занятия, исключает архив и историю и резервирует ближайшие свободные даты для подсказок. `RescheduleMissedAsync` перепроверяет пропуск, затем вызывает обычный перенос.

- **Практика.** Поменять порядок двух ID без нарушения уникального индекса и предложить даты для двух пропусков. **Контроль.** Почему предлагаемая дата ещё не считается занятой в БД? Почему обычное редактирование и замена во время сессии имеют разные условия?

- [ ] Урок 6.4 пройден после самостоятельного объяснения сценариев и сверки результата практики.

#### Урок 6.5. Шаблоны и планирование по шаблону (4 ч, средняя)

**Предварительно.** Уроки 5.4 и 6.4, FK и UTC. **Сценарии.** [S121](#s121), [S122](#s122), [S123](#s123), [S124](#s124), [S125](#s125), [S126](#s126), [S127](#s127).

**Исходники.** [WorkoutTemplatesController.cs](../FitGy/Controllers/WorkoutController/WorkoutTemplatesController.cs), [WorkoutTemplateService.cs](../FitGy/Services/WorkoutService/WorkoutTemplateService.cs), [WorkoutTemplate.cs](../FitGy/Models/Workout/WorkoutTemplate.cs), [WorkoutTemplateExercise.cs](../FitGy/Models/Workout/WorkoutTemplateExercise.cs).

**6.5.1.** `ListAsync/GetAsync`: владелец, дата создания, проекция строк по порядку. `CreateAsync` копирует тренировку с нагрузкой под блокировкой. `CreateCustomAsync` валидирует 1–30 активных уникальных упражнений и нагрузку. `DeleteAsync` удаляет шаблон со строками.

**6.5.2.** `GetApplicableItemsAsync` перепроверяет владельца, непустой состав, анкету, инвентарь и исключения. `ApplyAsync` заменяет план ещё не начатого занятия, `ScheduleAsync` создаёт тренировку на свободную дату в программе. `ToPlan` переносит порядок, подходы, вес, верхнюю границу повторов и RIR.

- **Практика.** Проследить шаблон с одним недоступным упражнением и два способа его применения. **Контроль.** Почему сохранить шаблон можно раньше, чем доказать, что его можно применить сейчас?

- [ ] Урок 6.5 пройден после самостоятельного объяснения сценариев и сверки результата практики.

### Этап 7. Выполнение тренировок и прогрессия (18 ч)

- **Цель.** Различать жизненные циклы сессии, подхода и результата.
- **Входные знания.** Уроки 5.4 и 6.4, уникальные индексы и блокировки.
- **Последовательность.** 7.1 → 7.2 → 7.3 → 7.4.
- **Сценарии.** [S128](#s128), [S129](#s129), [S130](#s130), [S131](#s131), [S132](#s132), [S133](#s133), [S134](#s134), [S135](#s135), [S136](#s136), [S137](#s137), [S138](#s138), [S139](#s139), [S140](#s140), [S141](#s141), [S142](#s142), [S143](#s143), [S144](#s144), [S145](#s145), [S146](#s146), [S147](#s147), [S148](#s148), [S149](#s149).
- **Ожидаемый результат.** Различать жизненные циклы сессии, подхода и результата.
- [ ] **Критерий завершения.** Нарисовать переходы статусов, руками вычислить итоги и прогрессию, объяснить поведение двух запросов на запись одной тренировки.

#### Урок 7.1. Старт сессии, пакетная запись и базовое завершение (4 ч, высокая)

**Предварительно.** Уроки 5.4 и 6.4, уникальные индексы и блокировки. **Сценарии.** [S128](#s128), [S129](#s129), [S130](#s130), [S131](#s131), [S132](#s132), [S133](#s133), [S134](#s134), [S135](#s135), [S136](#s136).

**Исходники.** [WorkoutSessionsController.cs](../FitGy/Controllers/WorkoutController/WorkoutSessionsController.cs), [WorkoutSessionsDtos.cs](../FitGy/DTOs/Workout/WorkoutSessionsDtos.cs), [WorkoutResultsController.cs](../FitGy/Controllers/WorkoutController/WorkoutResultsController.cs), [WorkoutResultsDtos.cs](../FitGy/DTOs/Workout/WorkoutResultsDtos.cs), [WorkoutSession.cs](../FitGy/Models/Workout/WorkoutSession.cs), [WorkoutResult.cs](../FitGy/Models/Workout/WorkoutResult.cs), [WorkoutSet.cs](../FitGy/Models/Workout/WorkoutSet.cs), [WorkoutLocks.cs](../FitGy/Data/WorkoutLocks.cs).

**7.1.1.** `StartWorkout` блокирует тренировку, проверяет существующую сессию и сохраняет `InProgress`. `GetSession/GetSessionByWorkout` читают по владельцу, по занятию при отсутствии возвращают `NotStarted`. `WorkoutResultsController` читает исторические агрегаты и подходы.

**7.1.2.** `CreateExerciseResult/UpdateExerciseResult → SaveExerciseResult → ValidateSets/IsPlannedExerciseAsync/BuildSets/ReplaceSets`: POST создаёт, PUT заменяет, проверяет совпадение ID запроса, активность, план и уникальные номера подходов. Проверить сохранение совместимого прежнего RIR при замене. `WorkoutResult.UpdateTotals`: число, сумма повторов, максимальный вес и суммарная длительность по завершённым подходам.

**7.1.3.** `CompleteWorkout` блокирует сессию, проверяет текущий статус и паузу, пишет завершение Detailed. Отдельно сравнить с дополнительными проверками live и быстрой отметкой.

- **Практика.** Два подхода одного упражнения и повтор POST. Предсказать результат PUT со сменой одного номера. **Контроль.** Почему связь результата с сессией и тренировкой составная?

- [ ] Урок 7.1 пройден после самостоятельного объяснения сценариев и сверки результата практики.

#### Урок 7.2. Интерактивная сессия: восстановление, пауза и отдых (5 ч, высокая)

**Предварительно.** Урок 7.1, UTC и конечные состояния. **Сценарии.** [S137](#s137), [S138](#s138), [S139](#s139), [S140](#s140), [S141](#s141), [S142](#s142).

**Исходники.** [WorkoutLiveController.cs](../FitGy/Controllers/WorkoutController/WorkoutLiveController.cs), [WorkoutLiveService.cs](../FitGy/Services/WorkoutService/WorkoutLiveService.cs), [WorkoutLocks.cs](../FitGy/Data/WorkoutLocks.cs).

**7.2.1.** `State → GetWorkoutState` собирает тренировку, план, сессию, результаты и подходы. `StartOrRestore` восстанавливает существующую сессию, проверяет исторические результаты и наличие плана перед созданием новой. Сопоставить с обычным `StartWorkout`, который возвращает конфликт при уже существующей сессии.

**7.2.2.** `Pause/Resume` управляют `PausedAtUtc/TotalPausedSeconds`; `EnsureActive/EnsureRunning` защищают переходы. `StartRest/StopRest` работают с серверными timestamp и длительностью, проверяют диапазон 0–3600 и состояние. `Summary/ElapsedSeconds/ActiveSeconds`: время от старта до точки отсечения, без накопленных пауз, остаток отдыха с нижней границей 0.

- **Практика.** Начало 10:00, пауза 10:05–10:07, текущее 10:10. Предсказать активные секунды и ответ повторного resume. **Контроль.** Какие состояния переживают повторный запрос и откуда берётся остаток отдыха?

- [ ] Урок 7.2 пройден после самостоятельного объяснения сценариев и сверки результата практики.

#### Урок 7.3. Интерактивная запись, подмена, завершение и быстрые отметки (5 ч, высокая)

**Предварительно.** Уроки 7.1–7.2, транзакции и агрегаты. **Сценарии.** [S143](#s143), [S144](#s144), [S145](#s145), [S146](#s146), [S147](#s147).

**Исходники.** [WorkoutLiveController.cs](../FitGy/Controllers/WorkoutController/WorkoutLiveController.cs), [WorkoutLiveService.cs](../FitGy/Services/WorkoutService/WorkoutLiveService.cs), [WorkoutCompletionController.cs](../FitGy/Controllers/WorkoutController/WorkoutCompletionController.cs), [WorkoutCompletionService.cs](../FitGy/Services/WorkoutService/WorkoutCompletionService.cs), [WorkoutResult.cs](../FitGy/Models/Workout/WorkoutResult.cs), [WorkoutSet.cs](../FitGy/Models/Workout/WorkoutSet.cs).

**7.3.1.** `SaveSet → UpsertSet`: lock сессии, проверка плана и полей, результат по паре сессия–упражнение, upsert по номеру подхода, пересчёт итогов. `Replace → ReplaceExercise`: только включённое в план упражнение, совместимость по первичным мышцам/инвентарю/исключениям и проверка истории.

**7.3.2.** `Finish`: валидирует отзыв и рейтинг, закрывает сессию в Detailed, сбрасывает таймер. Сверить, что завершение возможно и без подходов, и сопоставить с `CompleteWorkout`.

**7.3.3.** `MarkQuickAsync/UndoQuickAsync`: одна завершённая сессия Quick без подходов, запрет дубликатов/истории, отмена только для быстрой отметки и при отсутствии результатов. Различать статусы записи `Workout` и `WorkoutSession`.

- **Практика.** Составить таблицу переходов для обычного и быстрого завершения, в том числе гипотетических двух одновременных запросов. **Контроль.** Чем PUT одного подхода отличается от PUT результата целиком? Какие операции берут ту же блокировку тренировки?

- [ ] Урок 7.3 пройден после самостоятельного объяснения сценариев и сверки результата практики.

#### Урок 7.4. Рекомендации по прогрессии и подготовка к занятию (4 ч, высокая)

**Предварительно.** Уроки 6.2 и 7.3, группировки и RIR. **Сценарии.** [S148](#s148), [S149](#s149).

**Исходники.** [WorkoutGuidanceController.cs](../FitGy/Controllers/WorkoutController/WorkoutGuidanceController.cs), [WorkoutProgressionService.cs](../FitGy/Services/WorkoutService/WorkoutProgressionService.cs), [WorkoutProgressionRules.cs](../FitGy/Services/WorkoutService/WorkoutProgressionRules.cs).

**7.4.1.** `GetAsync` фильтрует завершённые Detailed сессии по владельцу и более ранней дате тренировки, выбирает недавние результаты и восстанавливает параметры прежних планов и завершённых подходов. Разобрать пропуск разминки и восстановления, совместимость предписаний.

**7.4.2.** `Assess/Keep`: все рабочие подходы должны быть записаны с достаточными повторами и RIR; для внешнего веса требуется одинаковый ненулевой вес и согласованность с текущим предписанием. Рекомендация +2,5%, округление до двух знаков от нуля; ветка для собственного веса отдельная. Изучить DTO рекомендации и отсутствие записи в план.

**7.4.3.** `PreparationAsync`: сегодняшняя программа и ограничения, разминка `min(10,max(4,duration/8))`, заминка `min(8,max(3,duration/12))` с целочисленным делением.

- **Практика.** Оценить план 3×8–12, RIR 2, 40 кг для 12/12/12 и 12/11/12. **Контроль.** Что изменится при неполных данных и записывает ли GET что-либо в БД?

- [ ] Урок 7.4 пройден после самостоятельного объяснения сценариев и сверки результата практики.

### Этап 8. Прогресс, отчёты и защита (16 ч)

- **Цель.** Собрать всю картину, связать данные с контрактами и отрепетировать защиту.
- **Входные знания.** Уроки 2.3 и 5.3, nullable числа, уникальность.
- **Последовательность.** 8.1 → 8.2 → 8.3 → 8.4.
- **Сценарии.** [S150](#s150), [S151](#s151), [S152](#s152), [S153](#s153), [S154](#s154), [S155](#s155), [S156](#s156), [S157](#s157), [S158](#s158), [S159](#s159), [S160](#s160), [S161](#s161).
- **Ожидаемый результат.** Собрать всю картину, связать данные с контрактами и отрепетировать защиту.
- [ ] **Критерий завершения.** Пройти сквозные цепочки с отладчиком, воспроизвести формулы, классифицировать тестовое покрытие и самостоятельно ответить на вопросы чек-листа.

#### Урок 8.1. Замеры тела и динамика веса (3 ч, базовая)

**Предварительно.** Уроки 2.3 и 5.3, nullable числа, уникальность. **Сценарии.** [S150](#s150), [S151](#s151), [S152](#s152), [S153](#s153), [S154](#s154), [S155](#s155).

**Исходники.** [ProgressController.cs](../FitGy/Controllers/ProgressController.cs), [ProgressDtos.cs](../FitGy/DTOs/Progress/ProgressDtos.cs), [BodyMeasurement.cs](../FitGy/Models/BodyMeasurement.cs).

**8.1.1.** `Measurements/Measurement`: принадлежность, интервалы, счётчик, пагинация, `ToResponse`. `Create/Update/Delete`: `Validate/Apply`, хотя бы один показатель, диапазоны и точность, дата, 409 за два замера одного пользователя в день и удаление по владельцу.

**8.1.2.** `WeightTrend`: диапазон 1–366 дней, только непустые веса, сортировка, разность между последней и первой точкой при наличии двух наблюдений.

- **Практика.** Проверить значение с тремя знаками дроби, два измерения одной датой и случай одной точки. **Контроль.** Почему исходный вес профиля не тождественен последнему замеру?

- [ ] Урок 8.1 пройден после самостоятельного объяснения сценариев и сверки результата практики.

#### Урок 8.2. Прогресс тренировок, рекорды и история питания (4 ч, средняя)

**Предварительно.** Уроки 4.5, 7.3 и 8.1, SQL joins и агрегаты. **Сценарии.** [S156](#s156), [S157](#s157), [S158](#s158), [S159](#s159).

**Исходники.** [ProgressController.cs](../FitGy/Controllers/ProgressController.cs), [WorkoutStatisticsService.cs](../FitGy/Services/WorkoutService/WorkoutStatisticsService.cs), [NutritionProgressService.cs](../FitGy/Services/NutritionService/NutritionProgressService.cs), [WorkoutResultTests.cs](../FitGy.Tests/WorkoutResultTests.cs).

**8.2.1.** `CompletedSets`: соединение подхода, результата, сессии, тренировки владельца и упражнения. Берутся завершённые подходы из завершённых сессий вне Quick. `GetStatisticsAsync`: подсчитать статусы, разбить по понедельникам, вычислить активные минуты без пауз, средний рейтинг, повторения и тоннаж Σ(вес × повторы).

**8.2.2.** `GetRecordsAsync/GetExerciseTrendAsync`: агрегировать по упражнению или дате, сравнить максимум веса, повторов и произведения; ограничения диапазонов берутся из `ProgressController`.

**8.2.3.** `NutritionProgressService.GetAsync` выбирает приёмы владельца с датами и снимки блюд, вычисляет дневные и общие суммы, считает неизвестные значения и процент съеденных приёмов. Сравнить подсчёт с отчётом конкретного меню и отличия в работе со старыми строками.

- **Практика.** Сравнить Detailed с двумя подходами и Quick на той же неделе, затем рассчитать питание при одной строке с неизвестными КБЖУ. **Контроль.** Почему тоннаж и максимальный разовый вес измеряют разные вещи?

- [ ] Урок 8.2 пройден после самостоятельного объяснения сценариев и сверки результата практики.

#### Урок 8.3. Сводка главной страницы (3 ч, средняя)

**Предварительно.** Уроки 8.1–8.2, проекции и даты. **Сценарии.** [S160](#s160).

**Исходники.** [DashboardController.cs](../FitGy/Controllers/DashboardController.cs), [DashboardService.cs](../FitGy/Services/DashboardService.cs), [NutritionProgressService.cs](../FitGy/Services/NutritionService/NutritionProgressService.cs).

**8.3.1.** `Today → DashboardService.GetAsync`: активная программа, сегодняшний список, день отдыха, ближайшее занятие, до пяти незавершённых, выбор последней сессии, статистика 28-дневного окна. Сверить фильтрацию архивов для разных карточек.

**8.3.2.** Найти последнюю запись веса и временной ряд, целевые БЖУ из настроек и съеденные КБЖУ через отчёт одного дня. Сопоставить норму, план и факт, пустые и неизвестные значения.

- **Практика.** Изобразить контракт дня отдыха с прошлыми незавершёнными сессиями и отсутствием замеров. **Контроль.** За счёт каких запросов собирается сводка и какие операции выполняются уже в памяти?

- [ ] Урок 8.3 пройден после самостоятельного объяснения сценариев и сверки результата практики.

#### Урок 8.4. Тестирование, отладка и репетиция защиты (6 ч, высокая)

**Предварительно.** Все предыдущие уроки, NUnit, тестовые данные. **Сценарии.** [S161](#s161).

**Исходники.** [AccountEmailTests.cs](../FitGy.Tests/AccountEmailTests.cs), [BalancedMenuTests.cs](../FitGy.Tests/BalancedMenuTests.cs), [CalorieCalculationTests.cs](../FitGy.Tests/CalorieCalculationTests.cs), [CatalogPreparationTests.cs](../FitGy.Tests/CatalogPreparationTests.cs), [CompositeMealTests.cs](../FitGy.Tests/CompositeMealTests.cs), [IngredientWeightTests.cs](../FitGy.Tests/IngredientWeightTests.cs), [MealAccessTests.cs](../FitGy.Tests/MealAccessTests.cs), [MealPlanGenerationTests.cs](../FitGy.Tests/MealPlanGenerationTests.cs), [ModelRelationshipsTests.cs](../FitGy.Tests/ModelRelationshipsTests.cs), [NutritionWorkflowTests.cs](../FitGy.Tests/NutritionWorkflowTests.cs), [RecipePlanningTests.cs](../FitGy.Tests/RecipePlanningTests.cs), [WorkoutResultTests.cs](../FitGy.Tests/WorkoutResultTests.cs), [FitGy.Tests.csproj](../FitGy.Tests/FitGy.Tests.csproj), [Auth.http](../FitGy/Auth.http), [FitGy.http](../FitGy/FitGy.http).

**8.4.1.** Разобрать тесты по строкам матрицы. Связать наборы `TestCase` с ветками формул, идентификацией блюд, доступом, историческими снимками, CSV и итогами подходов. `ModelRelationshipsTests` проверяет CLR/EF-метаданные через провайдер Npgsql без запуска PostgreSQL; `BalancedMenuTests.RealCatalogProducesVariedTwentyEightDayMenu` требует отдельную переменную подключения.

**8.4.2.** Открыть два `.http` как примеры ручных запросов. Сверить маршрут, авторизацию, HTTPS и CSRF с реестром перед использованием. Для практики использовать изолированную учебную БД или данные в памяти. Отдельно спроектировать проверки двух параллельных записей, ролей, чужого ID, 409 и отката транзакции.

**8.4.3.** Без подсказок объяснить по одному сквозному пути регистрации, генерации меню, генерации тренировок, записи сессии и сводки. После ответа сверить имена, порядок вызовов и граничный случай. Сделать вторую репетицию спустя день.

- **Контроль.** Какие утверждения подтверждают тесты? Какие требуют реальной PostgreSQL и запросов к запущенному API? **Практика.** Написать на бумаге план изменения ограничения или формулы, назвать затрагиваемые классы и тесты.

- [ ] Урок 8.4 пройден после самостоятельного объяснения сценариев и сверки результата практики.

## 5. Время и график подготовки

Ориентиры предполагают знание основ C# и первое глубокое знакомство с устройством FitGy. Учебный час здесь равен 60 минутам. Время ожидания настроенной базы и SMTP в оценку не включено.

| Уровень | Объём | В часах |
| --- | --- | --- |
| Общее понимание | Схема системы, ключевые сущности и по одному маршруту из аккаунта, питания, тренировок, прогресса; разбор одного граничного случая на подсистему | 36–44 |
| Уверенная защита | Все уроки 1–8. Чтение и трассировка с кодом, отладчик, ручные расчёты, практические задачи и репетиция | 132 базовых, 120–144 с разбросом |
| Глубокое владение | Дополнительные самостоятельные изменения в учебной копии, регрессии, чтение SQL и проверка конкурентных исполнений | 175–210 |

Для среднего уровня закладывать примерно 40% времени на чтение и разбор кода, 25% на вычисления и практику, 15% на отладчик, 10% на проговаривание и 10% на повторение и самопроверку. Эти доли уже входят в часы уроков.

| Часов в день | Минимум | Защита | Глубокое владение | Ритм |
| --- | --- | --- | --- | --- |
| 2 | 18–22 дней | 60–72 дней | 88–105 дней | Малые блоки, сложный урок на 2–4 занятия |
| 4 | 9–11 дней | 30–36 дней | 44–53 дней | Один обычный урок или половина сложного с разбором |
| 6 | 6–8 дней | 20–24 дней | 30–35 дней | Два блока по 3 часа с отдельной практикой |
| 8 | 5–6 дней | 15–18 дней | 22–27 дней | Два блока по 4 часа, второй с применением и объяснением |

Указаны учебные дни, округлённые вверх. Для 4 ч в день можно планировать по накопительному прогрессу. При переходе между этапами в середине занятия оставшееся время отдать упражнениям следующего этапа.

| Этап | Часы этапа | Накоплено | День завершения при 4 ч/день |
| --- | --- | --- | --- |
| 1 | 11 | 11 | 3 |
| 2 | 12 | 23 | 6 |
| 3 | 14 | 37 | 10 |
| 4 | 24 | 61 | 16 |
| 5 | 15 | 76 | 19 |
| 6 | 22 | 98 | 25 |
| 7 | 18 | 116 | 29 |
| 8 | 16 | 132 | 33 |

## 6. Чек-лист готовности к защите

- [ ] За две минуты объясняю топологию серверной части и регистрацию зависимостей.
- [ ] Воспроизвожу путь Register/Login/Logout, токен CSRF и проверку владельца.
- [ ] Различаю подтверждение почты, сброс пароля и смену адреса.
- [ ] Связываю пять ключевых таблиц питания и основные таблицы тренировок по FK.
- [ ] Самостоятельно вычисляю BMR, дневные калории, БЖУ и КБЖУ рецепта для простого входа.
- [ ] Объясняю, почему конкретный рецепт исключён, как выбирается порция и что хранится в снимке.
- [ ] Называю правила подбора упражнений, времени, предписаний, RIR и прогрессии.
- [ ] Отличаю обычную, интерактивную и быструю запись и вычисляю результат по подходам.
- [ ] Предсказываю статус чужого объекта, дубликата и запроса к архивной или завершённой записи.
- [ ] Объясняю, где уникальный индекс, где row lock, где advisory lock и что проверяется внутри транзакции.
- [ ] Могу ответить, что видит Dashboard из каждой подсистемы и почему в отчёте возможен null.
- [ ] Могу локализовать изменение функциональности до конкретных методов, данных и тестов.
- [ ] Могу объяснить ограничения текущего серверного кода и пропущенных тестов.

## 7. Фактические таблицы, ключи и связи

Направление в последнем столбце идёт от зависимой таблицы к главной. Указано поведение EF Core и, где задано, уникальность соответствующей связи. Основные ограничения перечислены в уроке 1.2 и в самом контексте.

| PostgreSQL | CLR-тип | PK | FK → главная таблица и поведение |
| --- | --- | --- | --- |
| `AspNetRoleClaims` | `IdentityRoleClaim<string>` | `Id` | `RoleId` → `AspNetRoles` (Cascade) |
| `AspNetRoles` | `IdentityRole` | `Id` | — |
| `AspNetUserClaims` | `IdentityUserClaim<string>` | `Id` | `UserId` → `AspNetUsers` (Cascade) |
| `AspNetUserLogins` | `IdentityUserLogin<string>` | `LoginProvider`, `ProviderKey` | `UserId` → `AspNetUsers` (Cascade) |
| `AspNetUserRoles` | `IdentityUserRole<string>` | `UserId`, `RoleId` | `RoleId` → `AspNetRoles` (Cascade)<br>`UserId` → `AspNetUsers` (Cascade) |
| `AspNetUserTokens` | `IdentityUserToken<string>` | `UserId`, `LoginProvider`, `Name` | `UserId` → `AspNetUsers` (Cascade) |
| `AspNetUsers` | `User` | `Id` | — |
| `BodyMeasurements` | `BodyMeasurement` | `Id` | `UserId` → `AspNetUsers` (Cascade) |
| `Equipment` | `Equipment` | `Id` | — |
| `ExerciseEquipments` | `ExerciseEquipment` | `ExerciseId`, `EquipmentId` | `EquipmentId` → `Equipment` (Restrict)<br>`ExerciseId` → `Exercises` (Cascade) |
| `ExerciseMuscles` | `ExerciseMuscle` | `ExerciseId`, `MuscleId` | `ExerciseId` → `Exercises` (Cascade)<br>`MuscleId` → `Muscles` (Restrict) |
| `Exercises` | `Exercise` | `Id` | — |
| `MealItemIngredients` | `MealItemIngredient` | `Id` | `MealItemId` → `MealItems` (Cascade) |
| `MealItems` | `MealItem` | `Id` | `MealId` → `Meals` (Restrict)<br>`ProductFoodId` → `ProductFoods` (Restrict)<br>`ReceptId` → `Recepts` (Restrict) |
| `MealPlans` | `MealPlan` | `Id` | `UserId` → `AspNetUsers` (Restrict) |
| `Meals` | `Meal` | `Id` | `MealPlanId` → `MealPlans` (Restrict) |
| `MuscleGroups` | `MuscleGroup` | `Id` | — |
| `MuscleModelMappings` | `MuscleModelMapping` | `ObjectName` | `MuscleId` → `Muscles` (Restrict) |
| `Muscles` | `Muscle` | `Id` | `MuscleGroupId` → `MuscleGroups` (Restrict) |
| `NutritionSettings` | `NutritionSettings` | `UserId` | `UserId` → `AspNetUsers` (Cascade, уникальный) |
| `PlanWorkouts` | `PlanWorkout` | `Id` | `ExerciseId` → `Exercises` (Restrict)<br>`WorkoutId` → `Workouts` (Restrict) |
| `ProductFoods` | `ProductFood` | `Id` | — |
| `ProductUnitConversions` | `ProductUnitConversion` | `Id` | `ProductFoodId` → `ProductFoods` (Restrict) |
| `ProfileUsers` | `ProfileUser` | `Id` | `UserId` → `AspNetUsers` (Cascade, уникальный) |
| `Recepts` | `Recept` | `Id` | — |
| `RecipeIngredients` | `RecipeIngredient` | `Id` | `ProductFoodId` → `ProductFoods` (Restrict)<br>`ReceptId` → `Recepts` (Cascade) |
| `TrainingSettings` | `TrainingSettings` | `UserId` | `UserId` → `AspNetUsers` (Cascade, уникальный) |
| `WorkoutPrograms` | `WorkoutProgram` | `Id` | `UserId` → `AspNetUsers` (Restrict) |
| `WorkoutResults` | `WorkoutResult` | `Id` | `ExerciseId` → `Exercises` (Restrict)<br>`WorkoutId` → `Workouts` (Restrict)<br>`WorkoutSessionId`, `WorkoutId` → `WorkoutSessions` (Restrict) |
| `WorkoutSessions` | `WorkoutSession` | `Id` | `WorkoutId` → `Workouts` (Restrict, уникальный) |
| `WorkoutSets` | `WorkoutSet` | `Id` | `WorkoutResultId` → `WorkoutResults` (Restrict) |
| `WorkoutTemplateExercises` | `WorkoutTemplateExercise` | `Id` | `ExerciseId` → `Exercises` (Restrict)<br>`WorkoutTemplateId` → `WorkoutTemplates` (Cascade) |
| `WorkoutTemplates` | `WorkoutTemplate` | `Id` | `UserId` → `AspNetUsers` (Restrict) |
| `Workouts` | `Workout` | `Id` | `WorkoutProgramId` → `WorkoutPrograms` (Restrict) |

## 8. Матрица покрытия исходников

Имена методов и классов извлечены из текущих исходников. Строка таблицы указывает уроки и сценарии, где используется файл. Для обработчиков указаны номера самих действий. Для других файлов перечислены связанные сценарии уроков. Служебные методы входят в разбор через их вызов либо через связанные определения.

| Файл | Класс, типы | Назначение и методы | Сценарии / уроки | Этап | Покрытие |
| --- | --- | --- | --- | --- | --- |
| [FitGy.Tests/AccountEmailTests.cs](../FitGy.Tests/AccountEmailTests.cs) | `AccountEmailTests` | Тестовые случаи NUnit. [LinkUsesConfiguredOriginAndPreservesTheToken](../FitGy.Tests/AccountEmailTests.cs#L10), [InvalidPublicUrlsAreRejected](../FitGy.Tests/AccountEmailTests.cs#L34) | уроки 2.2, 8.4 · [S011](#s011), [S012](#s012), [S013](#s013), [S014](#s014), [S015](#s015) и остальные из этих уроков | 2, 8 | 100% по файлу |
| [FitGy.Tests/BalancedMenuTests.cs](../FitGy.Tests/BalancedMenuTests.cs) | `BalancedMenuTests` | Тестовые случаи NUnit. [RecognizesDishesByCategoryAndMeaningfulTitle](../FitGy.Tests/BalancedMenuTests.cs#L12), [InfeasibleNutritionIsVisibleInThePlanResponse](../FitGy.Tests/BalancedMenuTests.cs#L23), [RealCatalogProducesVariedTwentyEightDayMenu](../FitGy.Tests/BalancedMenuTests.cs#L34) | уроки 4.2, 8.4 · [S040](#s040) | 4, 8 | 100% по файлу |
| [FitGy.Tests/CalorieCalculationTests.cs](../FitGy.Tests/CalorieCalculationTests.cs) | `CalorieCalculationTests` | Тестовые случаи NUnit. [UsesExplicitActivityAndAppliesGoal](../FitGy.Tests/CalorieCalculationTests.cs#L12), [UsesTrainingFrequencyForExistingProfiles](../FitGy.Tests/CalorieCalculationTests.cs#L24), [RejectsUnknownSettings](../FitGy.Tests/CalorieCalculationTests.cs#L33), [UsesBirthdayCutoff](../FitGy.Tests/CalorieCalculationTests.cs#L42), [Profile](../FitGy.Tests/CalorieCalculationTests.cs#L54), [Account](../FitGy.Tests/CalorieCalculationTests.cs#L61) | уроки 3.4, 8.4 · [S036](#s036), [S037](#s037), [S038](#s038) | 3, 8 | 100% по файлу |
| [FitGy.Tests/CatalogPreparationTests.cs](../FitGy.Tests/CatalogPreparationTests.cs) | `CatalogPreparationTests` | Тестовые случаи NUnit. [Recipe](../FitGy.Tests/CatalogPreparationTests.cs#L10), [Result](../FitGy.Tests/CatalogPreparationTests.cs#L15), [ImportedRecipeUsesExplicitlyEstimatedMassAndScaledNutrition](../FitGy.Tests/CatalogPreparationTests.cs#L19), [ExcludedProductsAndPartialNutritionBlockImportedRecipes](../FitGy.Tests/CatalogPreparationTests.cs#L29), [SaucesAreProcessedButAreNotStandaloneMeals](../FitGy.Tests/CatalogPreparationTests.cs#L36) | уроки 4.1, 8.4 · [S039](#s039) | 4, 8 | 100% по файлу |
| [FitGy.Tests/CompositeMealTests.cs](../FitGy.Tests/CompositeMealTests.cs) | `CompositeMealTests` | Тестовые случаи NUnit. [Dish](../FitGy.Tests/CompositeMealTests.cs#L11), [EachMealHasMainSideAndDrinkAndCountsTheirCombinedNutrition](../FitGy.Tests/CompositeMealTests.cs#L15), [DrinksCannotBecomeTheOnlyFoodInAMeal](../FitGy.Tests/CompositeMealTests.cs#L31), [ProductDrinkSavesCorrectGramsNutritionAndShopping](../FitGy.Tests/CompositeMealTests.cs#L40) | уроки 4.2, 8.4 · [S040](#s040) | 4, 8 | 100% по файлу |
| [FitGy.Tests/FitGy.Tests.csproj](../FitGy.Tests/FitGy.Tests.csproj) | — | Параметры сборки или запуска | уроки 8.4 · [S161](#s161) | 8 | 100% по файлу |
| [FitGy.Tests/IngredientWeightTests.cs](../FitGy.Tests/IngredientWeightTests.cs) | `IngredientWeightTests` | Тестовые случаи NUnit. [RangeUsesBothQuantities](../FitGy.Tests/IngredientWeightTests.cs#L10), [ReversedRangeCannotBeCalculated](../FitGy.Tests/IngredientWeightTests.cs#L22) | уроки 3.3, 8.4 · [S034](#s034), [S035](#s035) | 3, 8 | 100% по файлу |
| [FitGy.Tests/MealAccessTests.cs](../FitGy.Tests/MealAccessTests.cs) | `MealAccessTests` | Тестовые случаи NUnit. [VisibilityFollowsThePlanOwner](../FitGy.Tests/MealAccessTests.cs#L13), [ControllerRequiresAuthentication](../FitGy.Tests/MealAccessTests.cs#L44) | уроки 8.4 · [S161](#s161) | 8 | 100% по файлу |
| [FitGy.Tests/MealPlanGenerationTests.cs](../FitGy.Tests/MealPlanGenerationTests.cs) | `MealPlanGenerationTests` | Тестовые случаи NUnit. [BuildsAllDatesAndRequestedMeals](../FitGy.Tests/MealPlanGenerationTests.cs#L14), [MissingMealTypeReturnsNoPartialPlan](../FitGy.Tests/MealPlanGenerationTests.cs#L34), [PreferencesBreakTiesAndVarietyUsesAlternatives](../FitGy.Tests/MealPlanGenerationTests.cs#L44), [MatchingPortionTargetsProduceMatchingDailyNutrition](../FitGy.Tests/MealPlanGenerationTests.cs#L57), [ViewScalesSavedRecipeAndAddsMealAndDayTotals](../FitGy.Tests/MealPlanGenerationTests.cs#L70), [LegacyItemWithUnknownNutritionDoesNotProduceMisleadingZeroTotal](../FitGy.Tests/MealPlanGenerationTests.cs#L109), [Candidates](../FitGy.Tests/MealPlanGenerationTests.cs#L119), [Settings](../FitGy.Tests/MealPlanGenerationTests.cs#L137) | уроки 4.2, 8.4 · [S040](#s040) | 4, 8 | 100% по файлу |
| [FitGy.Tests/ModelRelationshipsTests.cs](../FitGy.Tests/ModelRelationshipsTests.cs) | `ModelRelationshipsTests` | Тестовые случаи NUnit. [FitGyEntitiesUseForeignKeysWithoutNavigationProperties](../FitGy.Tests/ModelRelationshipsTests.cs#L9) | уроки 8.4 · [S161](#s161) | 8 | 100% по файлу |
| [FitGy.Tests/NutritionWorkflowTests.cs](../FitGy.Tests/NutritionWorkflowTests.cs) | `NutritionWorkflowTests` | Тестовые случаи NUnit. [Item](../FitGy.Tests/NutritionWorkflowTests.cs#L10), [ShoppingAggregatesQuantitiesAndIgnoresStatuses](../FitGy.Tests/NutritionWorkflowTests.cs#L20), [ReplacementChangesShoppingAndNutritionTogether](../FitGy.Tests/NutritionWorkflowTests.cs#L42), [ShoppingMarksUnknownLegacyItemsAndSupportsDirectProducts](../FitGy.Tests/NutritionWorkflowTests.cs#L55), [DownloadEscapesQuotesAndSpreadsheetFormulas](../FitGy.Tests/NutritionWorkflowTests.cs#L67) | уроки 4.5, 8.4 · [S059](#s059), [S060](#s060), [S061](#s061) | 4, 8 | 100% по файлу |
| [FitGy.Tests/RecipePlanningTests.cs](../FitGy.Tests/RecipePlanningTests.cs) | `RecipePlanningTests` | Тестовые случаи NUnit. [ExclusionsAndUnknownProductsAreChecked](../FitGy.Tests/RecipePlanningTests.cs#L9), [Recipe](../FitGy.Tests/RecipePlanningTests.cs#L19) | уроки 4.1, 8.4 · [S039](#s039) | 4, 8 | 100% по файлу |
| [FitGy.Tests/WorkoutResultTests.cs](../FitGy.Tests/WorkoutResultTests.cs) | `WorkoutResultTests` | Тестовые случаи NUnit. [TotalsUseCompletedSetsOnly](../FitGy.Tests/WorkoutResultTests.cs#L8), [EmptyTotalsPreserveTheExistingNumericResponse](../FitGy.Tests/WorkoutResultTests.cs#L21) | уроки 8.2, 8.4 · [S156](#s156), [S157](#s157), [S158](#s158), [S159](#s159) | 8 | 100% по файлу |
| [FitGy.slnx](../FitGy.slnx) | — | Параметры сборки или запуска | уроки 1.1 · [S001](#s001), [S002](#s002), [S003](#s003) | 1 | 100% по файлу |
| [FitGy/Auth.http](../FitGy/Auth.http) | — | Ручной набор запросов | уроки 8.4 · [S161](#s161) | 8 | 100% по файлу |
| [FitGy/Controllers/AccountRecoveryController.cs](../FitGy/Controllers/AccountRecoveryController.cs) | `AccountRecoveryController` | Контроллер, привязка и обработка запросов. [RequestEmailConfirmation](../FitGy/Controllers/AccountRecoveryController.cs#L21), [ForgotPassword](../FitGy/Controllers/AccountRecoveryController.cs#L25), [ConfirmEmail](../FitGy/Controllers/AccountRecoveryController.cs#L29), [ResetPassword](../FitGy/Controllers/AccountRecoveryController.cs#L39), [RequestEmailChange](../FitGy/Controllers/AccountRecoveryController.cs#L63), [ChangeEmail](../FitGy/Controllers/AccountRecoveryController.cs#L92), [SendIfEligibleAsync](../FitGy/Controllers/AccountRecoveryController.cs#L114) | [S011](#s011), [S012](#s012), [S013](#s013), [S014](#s014), [S015](#s015), [S016](#s016) · уроки 2.2 | 2 | 100% по файлу |
| [FitGy/Controllers/AdminController.cs](../FitGy/Controllers/AdminController.cs) | `AdminController` | Контроллер, привязка и обработка запросов. [Page](../FitGy/Controllers/AdminController.cs#L17), [ListUsers](../FitGy/Controllers/AdminController.cs#L24), [SetAccess](../FitGy/Controllers/AdminController.cs#L49) | [S003](#s003), [S021](#s021), [S022](#s022) · уроки 1.1, 2.4 | 1, 2 | 100% по файлу |
| [FitGy/Controllers/AuthController.cs](../FitGy/Controllers/AuthController.cs) | `AuthController` | Контроллер, привязка и обработка запросов. [Register](../FitGy/Controllers/AuthController.cs#L31), [Login](../FitGy/Controllers/AuthController.cs#L84), [Logout](../FitGy/Controllers/AuthController.cs#L112), [Me](../FitGy/Controllers/AuthController.cs#L124), [GetCsrfToken](../FitGy/Controllers/AuthController.cs#L136) | [S006](#s006), [S007](#s007), [S008](#s008), [S009](#s009), [S010](#s010) · уроки 1.3, 2.1 | 1, 2 | 100% по файлу |
| [FitGy/Controllers/DashboardController.cs](../FitGy/Controllers/DashboardController.cs) | `DashboardController` | Контроллер, привязка и обработка запросов. [Today](../FitGy/Controllers/DashboardController.cs#L13) | [S160](#s160) · уроки 8.3 | 8 | 100% по файлу |
| [FitGy/Controllers/NutritionController/CaloriesController.cs](../FitGy/Controllers/NutritionController/CaloriesController.cs) | `CaloriesController` | Контроллер, привязка и обработка запросов. [Calculate](../FitGy/Controllers/NutritionController/CaloriesController.cs#L26) | [S036](#s036) · уроки 3.4 | 3 | 100% по файлу |
| [FitGy/Controllers/NutritionController/MealItemsController.cs](../FitGy/Controllers/NutritionController/MealItemsController.cs) | `MealItemsController` | Контроллер, привязка и обработка запросов. [GetMealItems](../FitGy/Controllers/NutritionController/MealItemsController.cs#L23), [GetMealItemById](../FitGy/Controllers/NutritionController/MealItemsController.cs#L36), [CreateMealItem](../FitGy/Controllers/NutritionController/MealItemsController.cs#L52), [UpdateMealItem](../FitGy/Controllers/NutritionController/MealItemsController.cs#L107), [DeleteMealItem](../FitGy/Controllers/NutritionController/MealItemsController.cs#L183), [MealStatusAsync](../FitGy/Controllers/NutritionController/MealItemsController.cs#L211) | [S047](#s047), [S048](#s048), [S049](#s049), [S050](#s050), [S051](#s051) · уроки 4.4 | 4 | 100% по файлу |
| [FitGy/Controllers/NutritionController/MealPlanGenerationController.cs](../FitGy/Controllers/NutritionController/MealPlanGenerationController.cs) | `MealPlanGenerationController` | Контроллер, привязка и обработка запросов. [Generate](../FitGy/Controllers/NutritionController/MealPlanGenerationController.cs#L22), [GetDays](../FitGy/Controllers/NutritionController/MealPlanGenerationController.cs#L177), [GetCandidates](../FitGy/Controllers/NutritionController/MealPlanGenerationController.cs#L192) | [S039](#s039), [S042](#s042), [S043](#s043) · уроки 4.1, 4.3 | 4 | 100% по файлу |
| [FitGy/Controllers/NutritionController/MealPlansController.cs](../FitGy/Controllers/NutritionController/MealPlansController.cs) | `MealPlansController` | Контроллер, привязка и обработка запросов. [GetMealPlans](../FitGy/Controllers/NutritionController/MealPlansController.cs#L21), [GetMealPlanById](../FitGy/Controllers/NutritionController/MealPlansController.cs#L34), [DeleteMealPlan](../FitGy/Controllers/NutritionController/MealPlansController.cs#L50) | [S044](#s044), [S045](#s045), [S046](#s046) · уроки 4.3 | 4 | 100% по файлу |
| [FitGy/Controllers/NutritionController/NutritionController.cs](../FitGy/Controllers/NutritionController/NutritionController.cs) | `NutritionController` | Контроллер, привязка и обработка запросов. [SetPortions](../FitGy/Controllers/NutritionController/NutritionController.cs#L20), [SetWeight](../FitGy/Controllers/NutritionController/NutritionController.cs#L31), [SetIngredients](../FitGy/Controllers/NutritionController/NutritionController.cs#L43), [Replace](../FitGy/Controllers/NutritionController/NutritionController.cs#L86), [Add](../FitGy/Controllers/NutritionController/NutritionController.cs#L137), [Delete](../FitGy/Controllers/NutritionController/NutritionController.cs#L159), [SetStatus](../FitGy/Controllers/NutritionController/NutritionController.cs#L167), [Shopping](../FitGy/Controllers/NutritionController/NutritionController.cs#L184), [DownloadShopping](../FitGy/Controllers/NutritionController/NutritionController.cs#L191), [Statistics](../FitGy/Controllers/NutritionController/NutritionController.cs#L206), [Settings](../FitGy/Controllers/NutritionController/NutritionController.cs#L215), [EditItem](../FitGy/Controllers/NutritionController/NutritionController.cs#L221), [EditMeal](../FitGy/Controllers/NutritionController/NutritionController.cs#L235), [LoadPlan](../FitGy/Controllers/NutritionController/NutritionController.cs#L255) | [S052](#s052), [S053](#s053), [S054](#s054), [S055](#s055), [S056](#s056), [S057](#s057), [S058](#s058), [S059](#s059), [S060](#s060), [S061](#s061) · уроки 4.4, 4.5 | 4 | 100% по файлу |
| [FitGy/Controllers/NutritionController/NutritionSettingsController.cs](../FitGy/Controllers/NutritionController/NutritionSettingsController.cs) | `NutritionSettingsController` | Контроллер, привязка и обработка запросов. [Get](../FitGy/Controllers/NutritionController/NutritionSettingsController.cs#L18), [Save](../FitGy/Controllers/NutritionController/NutritionSettingsController.cs#L31), [ToResponse](../FitGy/Controllers/NutritionController/NutritionSettingsController.cs#L104) | [S037](#s037), [S038](#s038) · уроки 3.4 | 3 | 100% по файлу |
| [FitGy/Controllers/NutritionController/ProductFoodsController.cs](../FitGy/Controllers/NutritionController/ProductFoodsController.cs) | `ProductFoodsController` | Контроллер, привязка и обработка запросов. [GetProductFoods](../FitGy/Controllers/NutritionController/ProductFoodsController.cs#L22), [GetSuggestions](../FitGy/Controllers/NutritionController/ProductFoodsController.cs#L40), [GetCategories](../FitGy/Controllers/NutritionController/ProductFoodsController.cs#L69), [GetProductFoodById](../FitGy/Controllers/NutritionController/ProductFoodsController.cs#L75), [CreateProductFood](../FitGy/Controllers/NutritionController/ProductFoodsController.cs#L90), [UpdateProductFood](../FitGy/Controllers/NutritionController/ProductFoodsController.cs#L115), [DeleteProductFood](../FitGy/Controllers/NutritionController/ProductFoodsController.cs#L141) | [S023](#s023), [S024](#s024), [S025](#s025), [S026](#s026), [S027](#s027), [S028](#s028), [S029](#s029) · уроки 3.1 | 3 | 100% по файлу |
| [FitGy/Controllers/NutritionController/ReceptsController.cs](../FitGy/Controllers/NutritionController/ReceptsController.cs) | `ReceptsController` | Контроллер, привязка и обработка запросов. [GetRecepts](../FitGy/Controllers/NutritionController/ReceptsController.cs#L27), [GetReceptById](../FitGy/Controllers/NutritionController/ReceptsController.cs#L49), [ProjectRecepts](../FitGy/Controllers/NutritionController/ReceptsController.cs#L64), [ValidateRecipe](../FitGy/Controllers/NutritionController/ReceptsController.cs#L95), [FindIngredientProducts](../FitGy/Controllers/NutritionController/ReceptsController.cs#L106), [InvalidIngredients](../FitGy/Controllers/NutritionController/ReceptsController.cs#L116), [BuildIngredients](../FitGy/Controllers/NutritionController/ReceptsController.cs#L120), [ApplyRecipe](../FitGy/Controllers/NutritionController/ReceptsController.cs#L127), [UpdateRecept](../FitGy/Controllers/NutritionController/ReceptsController.cs#L141), [DeleteRecept](../FitGy/Controllers/NutritionController/ReceptsController.cs#L166), [GetRecipeNutrition](../FitGy/Controllers/NutritionController/ReceptsController.cs#L190) | [S030](#s030), [S031](#s031), [S032](#s032), [S033](#s033), [S035](#s035) · уроки 3.2, 3.3 | 3 | 100% по файлу |
| [FitGy/Controllers/ProfileController.cs](../FitGy/Controllers/ProfileController.cs) | `ProfileController` | Контроллер, привязка и обработка запросов. [GetMyProfile](../FitGy/Controllers/ProfileController.cs#L28), [CreateProfile](../FitGy/Controllers/ProfileController.cs#L77), [UpdateProfile](../FitGy/Controllers/ProfileController.cs#L125), [UpdatePersonalDetails](../FitGy/Controllers/ProfileController.cs#L168), [IsTrainingGoalValid](../FitGy/Controllers/ProfileController.cs#L194) | [S017](#s017), [S018](#s018), [S019](#s019), [S020](#s020) · уроки 2.3 | 2 | 100% по файлу |
| [FitGy/Controllers/ProgressController.cs](../FitGy/Controllers/ProgressController.cs) | `ProgressController` | Контроллер, привязка и обработка запросов. [ToResponse](../FitGy/Controllers/ProgressController.cs#L24), [Validate](../FitGy/Controllers/ProgressController.cs#L28), [Apply](../FitGy/Controllers/ProgressController.cs#L51), [Measurements](../FitGy/Controllers/ProgressController.cs#L65), [Measurement](../FitGy/Controllers/ProgressController.cs#L82), [Create](../FitGy/Controllers/ProgressController.cs#L91), [Update](../FitGy/Controllers/ProgressController.cs#L106), [Delete](../FitGy/Controllers/ProgressController.cs#L121), [WeightTrend](../FitGy/Controllers/ProgressController.cs#L132), [WorkoutStats](../FitGy/Controllers/ProgressController.cs#L147), [PersonalRecords](../FitGy/Controllers/ProgressController.cs#L158), [ExerciseTrend](../FitGy/Controllers/ProgressController.cs#L167), [Nutrition](../FitGy/Controllers/ProgressController.cs#L177), [InvalidRange](../FitGy/Controllers/ProgressController.cs#L188); локальные: `Valid` | [S150](#s150), [S151](#s151), [S152](#s152), [S153](#s153), [S154](#s154), [S155](#s155), [S156](#s156), [S157](#s157), [S158](#s158), [S159](#s159) · уроки 8.1, 8.2 | 8 | 100% по файлу |
| [FitGy/Controllers/WorkoutController/EquipmentsController.cs](../FitGy/Controllers/WorkoutController/EquipmentsController.cs) | `EquipmentsController` | Контроллер, привязка и обработка запросов. [GetEquipments](../FitGy/Controllers/WorkoutController/EquipmentsController.cs#L22), [GetEquipmentById](../FitGy/Controllers/WorkoutController/EquipmentsController.cs#L33), [CreateEquipment](../FitGy/Controllers/WorkoutController/EquipmentsController.cs#L48), [UpdateEquipment](../FitGy/Controllers/WorkoutController/EquipmentsController.cs#L85), [DeleteEquipment](../FitGy/Controllers/WorkoutController/EquipmentsController.cs#L123) | [S062](#s062), [S063](#s063), [S064](#s064), [S065](#s065), [S066](#s066) · уроки 5.1 | 5 | 100% по файлу |
| [FitGy/Controllers/WorkoutController/ExerciseLibraryController.cs](../FitGy/Controllers/WorkoutController/ExerciseLibraryController.cs) | `ExerciseLibraryController` | Контроллер, привязка и обработка запросов. [Search](../FitGy/Controllers/WorkoutController/ExerciseLibraryController.cs#L15), [GetByMuscle](../FitGy/Controllers/WorkoutController/ExerciseLibraryController.cs#L71) | [S082](#s082), [S083](#s083) · уроки 5.2 | 5 | 100% по файлу |
| [FitGy/Controllers/WorkoutController/ExercisesController.cs](../FitGy/Controllers/WorkoutController/ExercisesController.cs) | `ExercisesController` | Контроллер, привязка и обработка запросов. [Responses](../FitGy/Controllers/WorkoutController/ExercisesController.cs#L17), [GetExercises](../FitGy/Controllers/WorkoutController/ExercisesController.cs#L26), [GetExerciseById](../FitGy/Controllers/WorkoutController/ExercisesController.cs#L60), [ValidateAsync](../FitGy/Controllers/WorkoutController/ExercisesController.cs#L67), [NormalizeStatus](../FitGy/Controllers/WorkoutController/ExercisesController.cs#L102), [ApplyFields](../FitGy/Controllers/WorkoutController/ExercisesController.cs#L109), [AddReferences](../FitGy/Controllers/WorkoutController/ExercisesController.cs#L121), [CreateExercise](../FitGy/Controllers/WorkoutController/ExercisesController.cs#L131), [UpdateExercise](../FitGy/Controllers/WorkoutController/ExercisesController.cs#L149), [DeleteExercise](../FitGy/Controllers/WorkoutController/ExercisesController.cs#L168) | [S067](#s067), [S068](#s068), [S069](#s069), [S070](#s070), [S071](#s071) · уроки 5.1 | 5 | 100% по файлу |
| [FitGy/Controllers/WorkoutController/MuscleGroupsController.cs](../FitGy/Controllers/WorkoutController/MuscleGroupsController.cs) | `MuscleGroupsController` | Контроллер, привязка и обработка запросов. [GetMuscleGroups](../FitGy/Controllers/WorkoutController/MuscleGroupsController.cs#L21), [GetMuscleGroupById](../FitGy/Controllers/WorkoutController/MuscleGroupsController.cs#L32), [CreateMuscleGroup](../FitGy/Controllers/WorkoutController/MuscleGroupsController.cs#L47), [UpdateMuscleGroup](../FitGy/Controllers/WorkoutController/MuscleGroupsController.cs#L84), [DeleteMuscleGroup](../FitGy/Controllers/WorkoutController/MuscleGroupsController.cs#L122) | [S072](#s072), [S073](#s073), [S074](#s074), [S075](#s075), [S076](#s076) · уроки 5.1 | 5 | 100% по файлу |
| [FitGy/Controllers/WorkoutController/MuscleModelController.cs](../FitGy/Controllers/WorkoutController/MuscleModelController.cs) | `MuscleModelController` | Контроллер, привязка и обработка запросов. [LoadCatalogAsync](../FitGy/Controllers/WorkoutController/MuscleModelController.cs#L23), [GetCatalog](../FitGy/Controllers/WorkoutController/MuscleModelController.cs#L29), [GetObject](../FitGy/Controllers/WorkoutController/MuscleModelController.cs#L42), [SaveMapping](../FitGy/Controllers/WorkoutController/MuscleModelController.cs#L70) | [S084](#s084), [S085](#s085), [S086](#s086) · уроки 5.2 | 5 | 100% по файлу |
| [FitGy/Controllers/WorkoutController/MusclesController.cs](../FitGy/Controllers/WorkoutController/MusclesController.cs) | `MusclesController` | Контроллер, привязка и обработка запросов. [GetMuscles](../FitGy/Controllers/WorkoutController/MusclesController.cs#L21), [GetMuscleById](../FitGy/Controllers/WorkoutController/MusclesController.cs#L41), [CreateMuscle](../FitGy/Controllers/WorkoutController/MusclesController.cs#L65), [UpdateMuscle](../FitGy/Controllers/WorkoutController/MusclesController.cs#L118), [DeleteMuscle](../FitGy/Controllers/WorkoutController/MusclesController.cs#L172) | [S077](#s077), [S078](#s078), [S079](#s079), [S080](#s080), [S081](#s081) · уроки 5.1 | 5 | 100% по файлу |
| [FitGy/Controllers/WorkoutController/PlanWorkoutsController.cs](../FitGy/Controllers/WorkoutController/PlanWorkoutsController.cs) | `PlanWorkoutsController` | Контроллер, привязка и обработка запросов. [ToResponse](../FitGy/Controllers/WorkoutController/PlanWorkoutsController.cs#L31), [Validate](../FitGy/Controllers/WorkoutController/PlanWorkoutsController.cs#L49), [OwnedPlans](../FitGy/Controllers/WorkoutController/PlanWorkoutsController.cs#L78), [AvailableOrder](../FitGy/Controllers/WorkoutController/PlanWorkoutsController.cs#L85), [GetPlanWorkouts](../FitGy/Controllers/WorkoutController/PlanWorkoutsController.cs#L102), [GetPlanWorkoutById](../FitGy/Controllers/WorkoutController/PlanWorkoutsController.cs#L120), [CreatePlanWorkout](../FitGy/Controllers/WorkoutController/PlanWorkoutsController.cs#L138), [UpdatePlanWorkout](../FitGy/Controllers/WorkoutController/PlanWorkoutsController.cs#L196), [DeletePlanWorkout](../FitGy/Controllers/WorkoutController/PlanWorkoutsController.cs#L298) | [S091](#s091), [S092](#s092), [S093](#s093), [S094](#s094), [S095](#s095) · уроки 5.4 | 5 | 100% по файлу |
| [FitGy/Controllers/WorkoutController/TrainingSettingsController.cs](../FitGy/Controllers/WorkoutController/TrainingSettingsController.cs) | `TrainingSettingsController` | Контроллер, привязка и обработка запросов. [Get](../FitGy/Controllers/WorkoutController/TrainingSettingsController.cs#L26), [Save](../FitGy/Controllers/WorkoutController/TrainingSettingsController.cs#L38), [ToResponse](../FitGy/Controllers/WorkoutController/TrainingSettingsController.cs#L114) | [S087](#s087), [S088](#s088) · уроки 5.3 | 5 | 100% по файлу |
| [FitGy/Controllers/WorkoutController/WorkoutCalendarController.cs](../FitGy/Controllers/WorkoutController/WorkoutCalendarController.cs) | `WorkoutCalendarController` | Контроллер, привязка и обработка запросов. [Preview](../FitGy/Controllers/WorkoutController/WorkoutCalendarController.cs#L24), [Program](../FitGy/Controllers/WorkoutController/WorkoutCalendarController.cs#L50) | [S089](#s089), [S090](#s090) · уроки 5.3 | 5 | 100% по файлу |
| [FitGy/Controllers/WorkoutController/WorkoutCompletionController.cs](../FitGy/Controllers/WorkoutController/WorkoutCompletionController.cs) | `WorkoutCompletionController` | Контроллер, привязка и обработка запросов. [QuickComplete](../FitGy/Controllers/WorkoutController/WorkoutCompletionController.cs#L15), [UndoQuickComplete](../FitGy/Controllers/WorkoutController/WorkoutCompletionController.cs#L24) | [S143](#s143), [S144](#s144) · уроки 7.3 | 7 | 100% по файлу |
| [FitGy/Controllers/WorkoutController/WorkoutEditingController.cs](../FitGy/Controllers/WorkoutController/WorkoutEditingController.cs) | `WorkoutEditingController` | Контроллер, привязка и обработка запросов. [Handle](../FitGy/Controllers/WorkoutController/WorkoutEditingController.cs#L15), [Card](../FitGy/Controllers/WorkoutController/WorkoutEditingController.cs#L25), [Alternatives](../FitGy/Controllers/WorkoutController/WorkoutEditingController.cs#L29), [Replace](../FitGy/Controllers/WorkoutController/WorkoutEditingController.cs#L34), [Add](../FitGy/Controllers/WorkoutController/WorkoutEditingController.cs#L39), [Remove](../FitGy/Controllers/WorkoutController/WorkoutEditingController.cs#L43), [Reorder](../FitGy/Controllers/WorkoutController/WorkoutEditingController.cs#L47), [Load](../FitGy/Controllers/WorkoutController/WorkoutEditingController.cs#L51), [Reschedule](../FitGy/Controllers/WorkoutController/WorkoutEditingController.cs#L56), [SetSkipped](../FitGy/Controllers/WorkoutController/WorkoutEditingController.cs#L61) | [S110](#s110), [S111](#s111), [S112](#s112), [S113](#s113), [S114](#s114), [S115](#s115), [S116](#s116), [S117](#s117), [S118](#s118) · уроки 6.4 | 6 | 100% по файлу |
| [FitGy/Controllers/WorkoutController/WorkoutGenerationController.cs](../FitGy/Controllers/WorkoutController/WorkoutGenerationController.cs) | `WorkoutGenerationController` | Контроллер, привязка и обработка запросов. [Preview](../FitGy/Controllers/WorkoutController/WorkoutGenerationController.cs#L14), [Generate](../FitGy/Controllers/WorkoutController/WorkoutGenerationController.cs#L29), [Valid](../FitGy/Controllers/WorkoutController/WorkoutGenerationController.cs#L49) | [S108](#s108), [S109](#s109) · уроки 6.3, 6.1 | 6 | 100% по файлу |
| [FitGy/Controllers/WorkoutController/WorkoutGuidanceController.cs](../FitGy/Controllers/WorkoutController/WorkoutGuidanceController.cs) | `WorkoutGuidanceController` | Контроллер, привязка и обработка запросов. [Progression](../FitGy/Controllers/WorkoutController/WorkoutGuidanceController.cs#L18), [Preparation](../FitGy/Controllers/WorkoutController/WorkoutGuidanceController.cs#L26), [Missed](../FitGy/Controllers/WorkoutController/WorkoutGuidanceController.cs#L34), [Recover](../FitGy/Controllers/WorkoutController/WorkoutGuidanceController.cs#L43) | [S119](#s119), [S120](#s120), [S148](#s148), [S149](#s149) · уроки 6.4, 7.4 | 6, 7 | 100% по файлу |
| [FitGy/Controllers/WorkoutController/WorkoutLiveController.cs](../FitGy/Controllers/WorkoutController/WorkoutLiveController.cs) | `WorkoutLiveController` | Контроллер, привязка и обработка запросов. [Execute](../FitGy/Controllers/WorkoutController/WorkoutLiveController.cs#L15), [State](../FitGy/Controllers/WorkoutController/WorkoutLiveController.cs#L23), [StartOrRestore](../FitGy/Controllers/WorkoutController/WorkoutLiveController.cs#L27), [Pause](../FitGy/Controllers/WorkoutController/WorkoutLiveController.cs#L31), [Resume](../FitGy/Controllers/WorkoutController/WorkoutLiveController.cs#L35), [StartRest](../FitGy/Controllers/WorkoutController/WorkoutLiveController.cs#L39), [StopRest](../FitGy/Controllers/WorkoutController/WorkoutLiveController.cs#L43), [SaveSet](../FitGy/Controllers/WorkoutController/WorkoutLiveController.cs#L47), [Replace](../FitGy/Controllers/WorkoutController/WorkoutLiveController.cs#L52), [Finish](../FitGy/Controllers/WorkoutController/WorkoutLiveController.cs#L57) | [S137](#s137), [S138](#s138), [S139](#s139), [S140](#s140), [S141](#s141), [S142](#s142), [S145](#s145), [S146](#s146), [S147](#s147) · уроки 7.2, 7.3 | 7 | 100% по файлу |
| [FitGy/Controllers/WorkoutController/WorkoutProgramsController.cs](../FitGy/Controllers/WorkoutController/WorkoutProgramsController.cs) | `WorkoutProgramsController` | Контроллер, привязка и обработка запросов. [ToResponse](../FitGy/Controllers/WorkoutController/WorkoutProgramsController.cs#L31), [ValidateRequest](../FitGy/Controllers/WorkoutController/WorkoutProgramsController.cs#L46), [Project](../FitGy/Controllers/WorkoutController/WorkoutProgramsController.cs#L72), [GetWorkoutPrograms](../FitGy/Controllers/WorkoutController/WorkoutProgramsController.cs#L84), [GetWorkoutProgramById](../FitGy/Controllers/WorkoutController/WorkoutProgramsController.cs#L102), [CreateWorkoutProgram](../FitGy/Controllers/WorkoutController/WorkoutProgramsController.cs#L122), [UpdateWorkoutProgram](../FitGy/Controllers/WorkoutController/WorkoutProgramsController.cs#L161), [DeleteWorkoutProgram](../FitGy/Controllers/WorkoutController/WorkoutProgramsController.cs#L217) | [S096](#s096), [S097](#s097), [S098](#s098), [S099](#s099), [S100](#s100) · уроки 5.4 | 5 | 100% по файлу |
| [FitGy/Controllers/WorkoutController/WorkoutResultsController.cs](../FitGy/Controllers/WorkoutController/WorkoutResultsController.cs) | `WorkoutResultsController` | Контроллер, привязка и обработка запросов. [UserWorkoutResults](../FitGy/Controllers/WorkoutController/WorkoutResultsController.cs#L30), [Project](../FitGy/Controllers/WorkoutController/WorkoutResultsController.cs#L41), [GetWorkoutResults](../FitGy/Controllers/WorkoutController/WorkoutResultsController.cs#L53), [GetWorkoutResultById](../FitGy/Controllers/WorkoutController/WorkoutResultsController.cs#L71) | [S129](#s129), [S130](#s130) · уроки 7.1 | 7 | 100% по файлу |
| [FitGy/Controllers/WorkoutController/WorkoutSessionsController.cs](../FitGy/Controllers/WorkoutController/WorkoutSessionsController.cs) | `WorkoutSessionsController` | Контроллер, привязка и обработка запросов. [ToResponse](../FitGy/Controllers/WorkoutController/WorkoutSessionsController.cs#L31), [ValidateSets](../FitGy/Controllers/WorkoutController/WorkoutSessionsController.cs#L44), [BuildSets](../FitGy/Controllers/WorkoutController/WorkoutSessionsController.cs#L74), [IsPlannedExerciseAsync](../FitGy/Controllers/WorkoutController/WorkoutSessionsController.cs#L90), [StartWorkout](../FitGy/Controllers/WorkoutController/WorkoutSessionsController.cs#L99), [GetSession](../FitGy/Controllers/WorkoutController/WorkoutSessionsController.cs#L158), [GetSessionByWorkout](../FitGy/Controllers/WorkoutController/WorkoutSessionsController.cs#L238), [CreateExerciseResult](../FitGy/Controllers/WorkoutController/WorkoutSessionsController.cs#L273), [UpdateExerciseResult](../FitGy/Controllers/WorkoutController/WorkoutSessionsController.cs#L277), [SaveExerciseResult](../FitGy/Controllers/WorkoutController/WorkoutSessionsController.cs#L287), [ReplaceSets](../FitGy/Controllers/WorkoutController/WorkoutSessionsController.cs#L344), [CompleteWorkout](../FitGy/Controllers/WorkoutController/WorkoutSessionsController.cs#L360) | [S131](#s131), [S132](#s132), [S133](#s133), [S134](#s134), [S135](#s135), [S136](#s136) · уроки 7.1 | 7 | 100% по файлу |
| [FitGy/Controllers/WorkoutController/WorkoutTemplatesController.cs](../FitGy/Controllers/WorkoutController/WorkoutTemplatesController.cs) | `WorkoutTemplatesController` | Контроллер, привязка и обработка запросов. [List](../FitGy/Controllers/WorkoutController/WorkoutTemplatesController.cs#L15), [Get](../FitGy/Controllers/WorkoutController/WorkoutTemplatesController.cs#L19), [Create](../FitGy/Controllers/WorkoutController/WorkoutTemplatesController.cs#L27), [Apply](../FitGy/Controllers/WorkoutController/WorkoutTemplatesController.cs#L40), [CreateCustom](../FitGy/Controllers/WorkoutController/WorkoutTemplatesController.cs#L49), [Delete](../FitGy/Controllers/WorkoutController/WorkoutTemplatesController.cs#L62), [Schedule](../FitGy/Controllers/WorkoutController/WorkoutTemplatesController.cs#L71) | [S121](#s121), [S122](#s122), [S123](#s123), [S124](#s124), [S125](#s125), [S126](#s126), [S127](#s127) · уроки 6.5 | 6 | 100% по файлу |
| [FitGy/Controllers/WorkoutController/WorkoutsController.cs](../FitGy/Controllers/WorkoutController/WorkoutsController.cs) | `WorkoutsController` | Контроллер, привязка и обработка запросов. [LockProgramAsync](../FitGy/Controllers/WorkoutController/WorkoutsController.cs#L31), [DateOccupiedAsync](../FitGy/Controllers/WorkoutController/WorkoutsController.cs#L40), [ToResponse](../FitGy/Controllers/WorkoutController/WorkoutsController.cs#L43), [ValidateRequest](../FitGy/Controllers/WorkoutController/WorkoutsController.cs#L55), [Project](../FitGy/Controllers/WorkoutController/WorkoutsController.cs#L73), [GetWorkouts](../FitGy/Controllers/WorkoutController/WorkoutsController.cs#L83), [GetWorkoutById](../FitGy/Controllers/WorkoutController/WorkoutsController.cs#L103), [CreateWorkout](../FitGy/Controllers/WorkoutController/WorkoutsController.cs#L127), [UpdateWorkout](../FitGy/Controllers/WorkoutController/WorkoutsController.cs#L175), [DeleteWorkout](../FitGy/Controllers/WorkoutController/WorkoutsController.cs#L234) | [S101](#s101), [S102](#s102), [S103](#s103), [S104](#s104), [S105](#s105) · уроки 5.4 | 5 | 100% по файлу |
| [FitGy/DTOs/Account/AccountRecoveryDtos.cs](../FitGy/DTOs/Account/AccountRecoveryDtos.cs) | `EmailRequest`, `VerifyEmailRequest`, `ResetPasswordRequest` | Транспортные контракты | уроки 1.3, 2.2 · [S011](#s011), [S012](#s012), [S013](#s013), [S014](#s014), [S015](#s015) и остальные из этих уроков | 1, 2 | 100% по файлу |
| [FitGy/DTOs/Account/AuthDtos.cs](../FitGy/DTOs/Account/AuthDtos.cs) | `RegisterRequest`, `LoginRequest` | Транспортные контракты | уроки 1.3, 2.1 · [S007](#s007), [S008](#s008), [S009](#s009), [S010](#s010) | 1, 2 | 100% по файлу |
| [FitGy/DTOs/Account/ProfileDtos.cs](../FitGy/DTOs/Account/ProfileDtos.cs) | `CreateProfileRequest`, `UpdateProfileRequest`, `PersonalDetailsRequest` | Транспортные контракты | уроки 1.3, 2.3 · [S017](#s017), [S018](#s018), [S019](#s019), [S020](#s020) | 1, 2 | 100% по файлу |
| [FitGy/DTOs/Admin/AdminDtos.cs](../FitGy/DTOs/Admin/AdminDtos.cs) | `AccessRequest` | Транспортные контракты | уроки 1.3, 2.4 · [S021](#s021), [S022](#s022) | 1, 2 | 100% по файлу |
| [FitGy/DTOs/Nutrition/CalorieCalculationResult.cs](../FitGy/DTOs/Nutrition/CalorieCalculationResult.cs) | `CalorieCalculationResult` | Транспортные контракты | уроки 1.3, 3.4 · [S036](#s036), [S037](#s037), [S038](#s038) | 1, 3 | 100% по файлу |
| [FitGy/DTOs/Nutrition/MealItemsDtos.cs](../FitGy/DTOs/Nutrition/MealItemsDtos.cs) | `CreateMealItemRequest` | Транспортные контракты | уроки 1.3, 4.4 · [S047](#s047), [S048](#s048), [S049](#s049), [S050](#s050), [S051](#s051) и остальные из этих уроков | 1, 4 | 100% по файлу |
| [FitGy/DTOs/Nutrition/MealPlanDaysResponse.cs](../FitGy/DTOs/Nutrition/MealPlanDaysResponse.cs) | `MealPlanDayResponse`, `MealPlanMealResponse`, `MealPlanDishResponse`, `MealPlanIngredientResponse`, `MealPlanDaysResponse` | Транспортные контракты | уроки 1.3, 4.3 · [S041](#s041), [S042](#s042), [S043](#s043), [S044](#s044), [S045](#s045) и остальные из этих уроков | 1, 4 | 100% по файлу |
| [FitGy/DTOs/Nutrition/MealPlanGenerationRequest.cs](../FitGy/DTOs/Nutrition/MealPlanGenerationRequest.cs) | `MealPlanGenerationRequest` | Транспортные контракты | уроки 1.3, 4.3 · [S041](#s041), [S042](#s042), [S043](#s043), [S044](#s044), [S045](#s045) и остальные из этих уроков | 1, 4 | 100% по файлу |
| [FitGy/DTOs/Nutrition/NutritionDtos.cs](../FitGy/DTOs/Nutrition/NutritionDtos.cs) | `WeightRequest`, `PortionRequest`, `RecipeRequest`, `IngredientRequest`, `IngredientsRequest`, `StatusRequest` | Транспортные контракты | уроки 1.3, 4.4 · [S047](#s047), [S048](#s048), [S049](#s049), [S050](#s050), [S051](#s051) и остальные из этих уроков | 1, 4 | 100% по файлу |
| [FitGy/DTOs/Nutrition/NutritionSettingsDtos.cs](../FitGy/DTOs/Nutrition/NutritionSettingsDtos.cs) | `NutritionSettingsRequest` | Транспортные контракты | уроки 1.3, 3.4 · [S036](#s036), [S037](#s037), [S038](#s038) | 1, 3 | 100% по файлу |
| [FitGy/DTOs/Nutrition/ProductFoodsDtos.cs](../FitGy/DTOs/Nutrition/ProductFoodsDtos.cs) | `ProductFoodRequest` | Транспортные контракты | уроки 1.3, 3.1 · [S023](#s023), [S024](#s024), [S025](#s025), [S026](#s026), [S027](#s027) и остальные из этих уроков | 1, 3 | 100% по файлу |
| [FitGy/DTOs/Nutrition/ReceptsDtos.cs](../FitGy/DTOs/Nutrition/ReceptsDtos.cs) | `RecipeIngredientRequest`, `UpdateReceptRequest`, `RecipeIngredientResponse`, `ReceptResponse` | Транспортные контракты | уроки 1.3, 3.2 · [S030](#s030), [S031](#s031), [S032](#s032), [S033](#s033) | 1, 3 | 100% по файлу |
| [FitGy/DTOs/Progress/ProgressDtos.cs](../FitGy/DTOs/Progress/ProgressDtos.cs) | `SaveMeasurementRequest`, `MeasurementResponse` | Транспортные контракты | уроки 1.3, 8.1 · [S150](#s150), [S151](#s151), [S152](#s152), [S153](#s153), [S154](#s154) и остальные из этих уроков | 1, 8 | 100% по файлу |
| [FitGy/DTOs/Workout/EquipmentsDtos.cs](../FitGy/DTOs/Workout/EquipmentsDtos.cs) | `CreateEquipmentRequest` | Транспортные контракты | уроки 1.3, 5.1 · [S062](#s062), [S063](#s063), [S064](#s064), [S065](#s065), [S066](#s066) и остальные из этих уроков | 1, 5 | 100% по файлу |
| [FitGy/DTOs/Workout/ExercisesDtos.cs](../FitGy/DTOs/Workout/ExercisesDtos.cs) | `CreateExerciseRequest` | Транспортные контракты | уроки 1.3, 5.1 · [S062](#s062), [S063](#s063), [S064](#s064), [S065](#s065), [S066](#s066) и остальные из этих уроков | 1, 5 | 100% по файлу |
| [FitGy/DTOs/Workout/MuscleGroupsDtos.cs](../FitGy/DTOs/Workout/MuscleGroupsDtos.cs) | `CreateMuscleGroupRequest` | Транспортные контракты | уроки 1.3, 5.1 · [S062](#s062), [S063](#s063), [S064](#s064), [S065](#s065), [S066](#s066) и остальные из этих уроков | 1, 5 | 100% по файлу |
| [FitGy/DTOs/Workout/MuscleModelDtos.cs](../FitGy/DTOs/Workout/MuscleModelDtos.cs) | `SaveMappingRequest` | Транспортные контракты | уроки 1.3, 5.2 · [S082](#s082), [S083](#s083), [S084](#s084), [S085](#s085), [S086](#s086) | 1, 5 | 100% по файлу |
| [FitGy/DTOs/Workout/MusclesDtos.cs](../FitGy/DTOs/Workout/MusclesDtos.cs) | `CreateMuscleRequest` | Транспортные контракты | уроки 1.3, 5.1 · [S062](#s062), [S063](#s063), [S064](#s064), [S065](#s065), [S066](#s066) и остальные из этих уроков | 1, 5 | 100% по файлу |
| [FitGy/DTOs/Workout/PlanWorkoutsDtos.cs](../FitGy/DTOs/Workout/PlanWorkoutsDtos.cs) | `SavePlanWorkoutRequest`, `PlanWorkoutResponse` | Транспортные контракты | уроки 1.3, 5.4 · [S091](#s091), [S092](#s092), [S093](#s093), [S094](#s094), [S095](#s095) и остальные из этих уроков | 1, 5 | 100% по файлу |
| [FitGy/DTOs/Workout/TrainingSettingsDtos.cs](../FitGy/DTOs/Workout/TrainingSettingsDtos.cs) | `SaveTrainingSettingsRequest` | Транспортные контракты | уроки 1.3, 5.3 · [S087](#s087), [S088](#s088), [S089](#s089), [S090](#s090) | 1, 5 | 100% по файлу |
| [FitGy/DTOs/Workout/WorkoutGenerationDtos.cs](../FitGy/DTOs/Workout/WorkoutGenerationDtos.cs) | `GenerateRequest` | Транспортные контракты | уроки 1.3, 6.3 · [S108](#s108), [S109](#s109) | 1, 6 | 100% по файлу |
| [FitGy/DTOs/Workout/WorkoutGuidanceDtos.cs](../FitGy/DTOs/Workout/WorkoutGuidanceDtos.cs) | `RecoverRequest` | Транспортные контракты | уроки 1.3, 6.4 · [S110](#s110), [S111](#s111), [S112](#s112), [S113](#s113), [S114](#s114) и остальные из этих уроков | 1, 6 | 100% по файлу |
| [FitGy/DTOs/Workout/WorkoutProgramsDtos.cs](../FitGy/DTOs/Workout/WorkoutProgramsDtos.cs) | `WorkoutProgramResponse`, `CreateWorkoutProgramRequest` | Транспортные контракты | уроки 1.3, 5.4 · [S091](#s091), [S092](#s092), [S093](#s093), [S094](#s094), [S095](#s095) и остальные из этих уроков | 1, 5 | 100% по файлу |
| [FitGy/DTOs/Workout/WorkoutResultsDtos.cs](../FitGy/DTOs/Workout/WorkoutResultsDtos.cs) | `WorkoutResultResponse` | Транспортные контракты | уроки 1.3, 7.1 · [S128](#s128), [S129](#s129), [S130](#s130), [S131](#s131), [S132](#s132) и остальные из этих уроков | 1, 7 | 100% по файлу |
| [FitGy/DTOs/Workout/WorkoutSessionsDtos.cs](../FitGy/DTOs/Workout/WorkoutSessionsDtos.cs) | `StartWorkoutRequest`, `WorkoutSessionResponse`, `SaveWorkoutSetRequest`, `SaveExerciseResultRequest` | Транспортные контракты | уроки 1.3, 7.1 · [S128](#s128), [S129](#s129), [S130](#s130), [S131](#s131), [S132](#s132) и остальные из этих уроков | 1, 7 | 100% по файлу |
| [FitGy/DTOs/Workout/WorkoutsDtos.cs](../FitGy/DTOs/Workout/WorkoutsDtos.cs) | `CreateWorkoutRequest`, `WorkoutResponse` | Транспортные контракты | уроки 1.3, 5.4 · [S091](#s091), [S092](#s092), [S093](#s093), [S094](#s094), [S095](#s095) и остальные из этих уроков | 1, 5 | 100% по файлу |
| [FitGy/Data/FitGyDbContext.cs](../FitGy/Data/FitGyDbContext.cs) | `FitGyDbContext` | EF Core, Fluent API, модель Npgsql и область владения. [WorkoutsForUser](../FitGy/Data/FitGyDbContext.cs#L49), [OnModelCreating](../FitGy/Data/FitGyDbContext.cs#L53) | [S004](#s004) · уроки 1.2, 1.3 | 1 | 100% по файлу |
| [FitGy/Data/MealAccess.cs](../FitGy/Data/MealAccess.cs) | `MealAccess` | Видимость планов, приёмов, позиций и блокировка. [LockMealAsync](../FitGy/Data/MealAccess.cs#L11), [VisibleTo](../FitGy/Data/MealAccess.cs#L14), [VisibleTo](../FitGy/Data/MealAccess.cs#L21), [VisibleTo](../FitGy/Data/MealAccess.cs#L28), [Scope](../FitGy/Data/MealAccess.cs#L35) | [S005](#s005) · уроки 1.3, 4.3, 4.4 | 1, 4 | 100% по файлу |
| [FitGy/Data/MuscleModelCatalog.cs](../FitGy/Data/MuscleModelCatalog.cs) | `MuscleModelCatalog`, `Part` | Чтение серверного JSON каталога объектов. [LoadAsync](../FitGy/Data/MuscleModelCatalog.cs#L10) | уроки 5.2 · [S082](#s082), [S083](#s083), [S084](#s084), [S085](#s085), [S086](#s086) | 5 | 100% по файлу |
| [FitGy/Data/WorkoutLocks.cs](../FitGy/Data/WorkoutLocks.cs) | `WorkoutLocks` | Транзакционные блокировки тренировки и сессии. [LockWorkoutAsync](../FitGy/Data/WorkoutLocks.cs#L8), [LockSessionAsync](../FitGy/Data/WorkoutLocks.cs#L21) | уроки 1.3, 6.4, 7.1, 7.2 · [S110](#s110), [S111](#s111), [S112](#s112), [S113](#s113), [S114](#s114) и остальные из этих уроков | 1, 6, 7 | 100% по файлу |
| [FitGy/FitGy.csproj](../FitGy/FitGy.csproj) | — | Параметры сборки или запуска | уроки 1.1 · [S001](#s001), [S002](#s002), [S003](#s003) | 1 | 100% по файлу |
| [FitGy/FitGy.http](../FitGy/FitGy.http) | — | Ручной набор запросов | уроки 8.4 · [S161](#s161) | 8 | 100% по файлу |
| [FitGy/Models/BodyMeasurement.cs](../FitGy/Models/BodyMeasurement.cs) | `BodyMeasurement` | Модель таблицы `BodyMeasurements`. Поля: `Id`, `UserId`, `Date`, `WeightKg`, `ChestCm`, `WaistCm`, `HipsCm`, `BicepsCm`, `ThighCm`, `NeckCm`, `Notes`, `UpdatedAtUtc` | уроки 1.2, 8.1 · [S150](#s150), [S151](#s151), [S152](#s152), [S153](#s153), [S154](#s154) и остальные из этих уроков | 1, 8 | 100% по файлу |
| [FitGy/Models/Nutrition/Meal.cs](../FitGy/Models/Nutrition/Meal.cs) | `Meal` | Модель таблицы `Meals`. Поля: `Id`, `MealType`, `Time`, `Date`, `ConsumptionStatus`, `MarkedTime`, `MealPlanId` | уроки 1.2, 4.3 · [S041](#s041), [S042](#s042), [S043](#s043), [S044](#s044), [S045](#s045) и остальные из этих уроков | 1, 4 | 100% по файлу |
| [FitGy/Models/Nutrition/MealItem.cs](../FitGy/Models/Nutrition/MealItem.cs) | `MealItem` | Модель таблицы `MealItems`. Поля: `Id`, `Quantity`, `PlannedRecipeName`, `PlannedCookingMethod`, `GramsPerPortion`, `CaloriesPerPortion`, `ProteinsPerPortion`, `FatsPerPortion`, `CarbohydratesPerPortion`, `MealId`, `ProductFoodId`, `ReceptId` | уроки 1.2, 4.3 · [S041](#s041), [S042](#s042), [S043](#s043), [S044](#s044), [S045](#s045) и остальные из этих уроков | 1, 4 | 100% по файлу |
| [FitGy/Models/Nutrition/MealItemIngredient.cs](../FitGy/Models/Nutrition/MealItemIngredient.cs) | `MealItemIngredient` | Модель таблицы `MealItemIngredients`. Поля: `Id`, `MealItemId`, `Position`, `ProductId`, `Name`, `GramsPerPortion`, `CaloriesPer100Grams`, `ProteinsPer100Grams`, `FatsPer100Grams`, `CarbohydratesPer100Grams` | уроки 1.2 · [S004](#s004) | 1 | 100% по файлу |
| [FitGy/Models/Nutrition/MealPlan.cs](../FitGy/Models/Nutrition/MealPlan.cs) | `MealPlan` | Модель таблицы `MealPlans`. Поля: `Id`, `Goal`, `DailyCalories`, `Proteins`, `Fats`, `Carbohydrates`, `StartDate`, `EndDate`, `Status`, `UserId`, `GenerationKey` | уроки 1.2, 4.3 · [S041](#s041), [S042](#s042), [S043](#s043), [S044](#s044), [S045](#s045) и остальные из этих уроков | 1, 4 | 100% по файлу |
| [FitGy/Models/Nutrition/NutritionSettings.cs](../FitGy/Models/Nutrition/NutritionSettings.cs) | `NutritionSettings` | Модель таблицы `NutritionSettings`. Поля: `UserId`, `Goal`, `ActivityLevel`, `PreferredProductIds`, `ExcludedProductIds`, `DailyCalories`, `Proteins`, `Fats`, `Carbohydrates`, `CalculatedTime` | уроки 1.2, 3.4 · [S036](#s036), [S037](#s037), [S038](#s038) | 1, 3 | 100% по файлу |
| [FitGy/Models/Nutrition/ProductFood.cs](../FitGy/Models/Nutrition/ProductFood.cs) | `ProductFood` | Модель таблицы `ProductFoods`. Поля: `Id`, `Name`, `Category`, `Calories`, `Proteins`, `Fats`, `Carbohydrates` | уроки 1.2, 3.1 · [S023](#s023), [S024](#s024), [S025](#s025), [S026](#s026), [S027](#s027) и остальные из этих уроков | 1, 3 | 100% по файлу |
| [FitGy/Models/Nutrition/ProductUnitConversion.cs](../FitGy/Models/Nutrition/ProductUnitConversion.cs) | `ProductUnitConversion` | Модель таблицы `ProductUnitConversions`. Поля: `Id`, `ProductFoodId`, `Unit`, `GramsPerUnit` | уроки 1.2, 3.1 · [S023](#s023), [S024](#s024), [S025](#s025), [S026](#s026), [S027](#s027) и остальные из этих уроков | 1, 3 | 100% по файлу |
| [FitGy/Models/Nutrition/Recept.cs](../FitGy/Models/Nutrition/Recept.cs) | `Recept` | Модель таблицы `Recepts`. Поля: `Id`, `SourceLink`, `SourceCategory`, `Name`, `Description`, `CookingMethod`, `CookingTimeMinutes`, `Servings`, `Calories`, `Proteins`, `Fats`, `Carbohydrates` | уроки 1.2, 3.2 · [S030](#s030), [S031](#s031), [S032](#s032), [S033](#s033) | 1, 3 | 100% по файлу |
| [FitGy/Models/Nutrition/RecipeIngredient.cs](../FitGy/Models/Nutrition/RecipeIngredient.cs) | `RecipeIngredient` | Модель таблицы `RecipeIngredients`. Поля: `Id`, `Name`, `Quantity`, `QuantityMax`, `Unit`, `ReceptId`, `ProductFoodId` | уроки 1.2, 3.2 · [S030](#s030), [S031](#s031), [S032](#s032), [S033](#s033) | 1, 3 | 100% по файлу |
| [FitGy/Models/ProfileUser.cs](../FitGy/Models/ProfileUser.cs) | `ProfileUser` | Модель таблицы `ProfileUsers`. Поля: `Id`, `Height`, `Weight`, `FitnessLevel`, `TrainingGoal`, `TrainingFrequency`, `AvailableEquipment`, `UserId` | уроки 1.2, 2.3 · [S017](#s017), [S018](#s018), [S019](#s019), [S020](#s020) | 1, 2 | 100% по файлу |
| [FitGy/Models/User.cs](../FitGy/Models/User.cs) | `User` | Модель таблицы `AspNetUsers`. Поля: `FullName`, `BirthDate`, `Gender` | уроки 1.2, 2.1, 2.4 · [S007](#s007), [S008](#s008), [S009](#s009), [S010](#s010), [S021](#s021) и остальные из этих уроков | 1, 2 | 100% по файлу |
| [FitGy/Models/Workout/Equipment.cs](../FitGy/Models/Workout/Equipment.cs) | `Equipment` | Модель таблицы `Equipment`. Поля: `Id`, `Name`, `Description`, `Type` | уроки 1.2, 5.1 · [S062](#s062), [S063](#s063), [S064](#s064), [S065](#s065), [S066](#s066) и остальные из этих уроков | 1, 5 | 100% по файлу |
| [FitGy/Models/Workout/Exercise.cs](../FitGy/Models/Workout/Exercise.cs) | `Exercise` | Модель таблицы `Exercises`. Поля: `Id`, `Name`, `Description`, `ExecutionTechnique`, `DifficultyLevel`, `Status`, `MovementType`, `LoadType`, `IsBodyweight` | уроки 1.2, 5.1 · [S062](#s062), [S063](#s063), [S064](#s064), [S065](#s065), [S066](#s066) и остальные из этих уроков | 1, 5 | 100% по файлу |
| [FitGy/Models/Workout/ExerciseEquipment.cs](../FitGy/Models/Workout/ExerciseEquipment.cs) | `ExerciseEquipment` | Модель таблицы `ExerciseEquipments`. Поля: `ExerciseId`, `EquipmentId` | уроки 1.2, 5.1 · [S062](#s062), [S063](#s063), [S064](#s064), [S065](#s065), [S066](#s066) и остальные из этих уроков | 1, 5 | 100% по файлу |
| [FitGy/Models/Workout/ExerciseMuscle.cs](../FitGy/Models/Workout/ExerciseMuscle.cs) | `ExerciseMuscle` | Модель таблицы `ExerciseMuscles`. Поля: `ExerciseId`, `MuscleId`, `IsPrimary` | уроки 1.2, 5.1 · [S062](#s062), [S063](#s063), [S064](#s064), [S065](#s065), [S066](#s066) и остальные из этих уроков | 1, 5 | 100% по файлу |
| [FitGy/Models/Workout/Muscle.cs](../FitGy/Models/Workout/Muscle.cs) | `Muscle` | Модель таблицы `Muscles`. Поля: `Id`, `Name`, `Description`, `Location`, `MuscleGroupId` | уроки 1.2, 5.1 · [S062](#s062), [S063](#s063), [S064](#s064), [S065](#s065), [S066](#s066) и остальные из этих уроков | 1, 5 | 100% по файлу |
| [FitGy/Models/Workout/MuscleGroup.cs](../FitGy/Models/Workout/MuscleGroup.cs) | `MuscleGroup` | Модель таблицы `MuscleGroups`. Поля: `Id`, `Name`, `Description`, `Location` | уроки 1.2, 5.1 · [S062](#s062), [S063](#s063), [S064](#s064), [S065](#s065), [S066](#s066) и остальные из этих уроков | 1, 5 | 100% по файлу |
| [FitGy/Models/Workout/MuscleModelMapping.cs](../FitGy/Models/Workout/MuscleModelMapping.cs) | `MuscleModelMapping` | Модель таблицы `MuscleModelMappings`. Поля: `ObjectName`, `MuscleId` | уроки 1.2, 5.2 · [S082](#s082), [S083](#s083), [S084](#s084), [S085](#s085), [S086](#s086) | 1, 5 | 100% по файлу |
| [FitGy/Models/Workout/PlanWorkout.cs](../FitGy/Models/Workout/PlanWorkout.cs) | `PlanWorkout` | Модель таблицы `PlanWorkouts`. Поля: `Id`, `Sets`, `Repetitions`, `RepetitionsMax`, `RepsInReserve`, `Weight`, `Order`, `RestSeconds`, `IsWarmup`, `Notes`, `WorkoutId`, `ExerciseId` | уроки 1.2, 5.4 · [S091](#s091), [S092](#s092), [S093](#s093), [S094](#s094), [S095](#s095) и остальные из этих уроков | 1, 5 | 100% по файлу |
| [FitGy/Models/Workout/TrainingSettings.cs](../FitGy/Models/Workout/TrainingSettings.cs) | `TrainingSettings` | Модель таблицы `TrainingSettings`. Поля: `UserId`, `Goal`, `FitnessLevel`, `TrainingLocation`, `DaysPerWeek`, `SessionDurationMinutes`, `TrainingDays`, `EquipmentIds`, `Restrictions`, `UpdatedAtUtc` | уроки 1.2, 5.3 · [S087](#s087), [S088](#s088), [S089](#s089), [S090](#s090) | 1, 5 | 100% по файлу |
| [FitGy/Models/Workout/Workout.cs](../FitGy/Models/Workout/Workout.cs) | `Workout` | Модель таблицы `Workouts`. Поля: `Id`, `Title`, `IsRecovery`, `Date`, `DurationMinutes`, `SequenceNumber`, `Status`, `WorkoutProgramId` | уроки 1.2, 5.4 · [S091](#s091), [S092](#s092), [S093](#s093), [S094](#s094), [S095](#s095) и остальные из этих уроков | 1, 5 | 100% по файлу |
| [FitGy/Models/Workout/WorkoutProgram.cs](../FitGy/Models/Workout/WorkoutProgram.cs) | `WorkoutProgram` | Модель таблицы `WorkoutPrograms`. Поля: `Id`, `UserId`, `Name`, `Goal`, `StartDate`, `EndDate`, `WorkoutsPerWeek`, `Status`, `IsArchived` | уроки 1.2, 5.4 · [S091](#s091), [S092](#s092), [S093](#s093), [S094](#s094), [S095](#s095) и остальные из этих уроков | 1, 5 | 100% по файлу |
| [FitGy/Models/Workout/WorkoutResult.cs](../FitGy/Models/Workout/WorkoutResult.cs) | `WorkoutResult` | Модель таблицы `WorkoutResults`. [UpdateTotals](../FitGy/Models/Workout/WorkoutResult.cs#L23). Поля: `Id`, `Sets`, `Repetitions`, `Weight`, `DurationSeconds`, `WorkoutId`, `ExerciseId`, `WorkoutSessionId` | [S128](#s128) · уроки 7.1, 1.2, 7.3 | 1, 7 | 100% по файлу |
| [FitGy/Models/Workout/WorkoutSession.cs](../FitGy/Models/Workout/WorkoutSession.cs) | `WorkoutSession` | Модель таблицы `WorkoutSessions`. Поля: `Id`, `WorkoutId`, `StartedAtUtc`, `CompletedAtUtc`, `Status`, `CompletionMode`, `PausedAtUtc`, `TotalPausedSeconds`, `RestStartedAtUtc`, `RestDurationSeconds`, `Rating`, `Feedback` | уроки 1.2, 7.1 · [S128](#s128), [S129](#s129), [S130](#s130), [S131](#s131), [S132](#s132) и остальные из этих уроков | 1, 7 | 100% по файлу |
| [FitGy/Models/Workout/WorkoutSet.cs](../FitGy/Models/Workout/WorkoutSet.cs) | `WorkoutSet` | Модель таблицы `WorkoutSets`. Поля: `Id`, `WorkoutResultId`, `SetNumber`, `Repetitions`, `RepsInReserve`, `Weight`, `DurationSeconds`, `IsCompleted` | уроки 1.2, 7.1, 7.3 · [S128](#s128), [S129](#s129), [S130](#s130), [S131](#s131), [S132](#s132) и остальные из этих уроков | 1, 7 | 100% по файлу |
| [FitGy/Models/Workout/WorkoutTemplate.cs](../FitGy/Models/Workout/WorkoutTemplate.cs) | `WorkoutTemplate` | Модель таблицы `WorkoutTemplates`. Поля: `Id`, `UserId`, `Name`, `Goal`, `CreatedAtUtc` | уроки 1.2, 6.5 · [S121](#s121), [S122](#s122), [S123](#s123), [S124](#s124), [S125](#s125) и остальные из этих уроков | 1, 6 | 100% по файлу |
| [FitGy/Models/Workout/WorkoutTemplateExercise.cs](../FitGy/Models/Workout/WorkoutTemplateExercise.cs) | `WorkoutTemplateExercise` | Модель таблицы `WorkoutTemplateExercises`. Поля: `Id`, `WorkoutTemplateId`, `ExerciseId`, `Order`, `Sets`, `Repetitions`, `RepetitionsMax`, `RepsInReserve`, `Weight`, `RestSeconds`, `IsWarmup`, `Notes` | уроки 1.2, 6.5 · [S121](#s121), [S122](#s122), [S123](#s123), [S124](#s124), [S125](#s125) и остальные из этих уроков | 1, 6 | 100% по файлу |
| [FitGy/Program.cs](../FitGy/Program.cs) | — | Конвейер, DI и minimal endpoint | [S001](#s001), [S002](#s002) · уроки 1.1 | 1 | 100% по файлу |
| [FitGy/Properties/launchSettings.json](../FitGy/Properties/launchSettings.json) | — | Параметры сборки или запуска | уроки 1.1 · [S001](#s001), [S002](#s002), [S003](#s003) | 1 | 100% по файлу |
| [FitGy/Services/AccountEmail.cs](../FitGy/Services/AccountEmail.cs) | `AccountEmailOptions`, `AccountEmail` | Реализация этапа подтверждение почты, восстановление и смена адреса. [SendAsync](../FitGy/Services/AccountEmail.cs#L30), [CreateLink](../FitGy/Services/AccountEmail.cs#L42) | уроки 2.2 · [S011](#s011), [S012](#s012), [S013](#s013), [S014](#s014), [S015](#s015) и остальные из этих уроков | 2 | 100% по файлу |
| [FitGy/Services/DashboardService.cs](../FitGy/Services/DashboardService.cs) | `DashboardService`, `WorkoutCard`, `WeightCard`, `NutritionCard`, `Dashboard` | Реализация этапа сводка главной страницы. [GetAsync](../FitGy/Services/DashboardService.cs#L19); локальные: `Card` | уроки 8.3 · [S160](#s160) | 8 | 100% по файлу |
| [FitGy/Services/NutritionService/CalorieCalculationService.cs](../FitGy/Services/NutritionService/CalorieCalculationService.cs) | `CalorieCalculationService` | Реализация этапа профиль и персональные данные, настройки питания, суточная норма и бжу. [AgeOn](../FitGy/Services/NutritionService/CalorieCalculationService.cs#L8), [TryCalculate](../FitGy/Services/NutritionService/CalorieCalculationService.cs#L14) | уроки 2.3, 3.4 · [S017](#s017), [S018](#s018), [S019](#s019), [S020](#s020), [S036](#s036) и остальные из этих уроков | 2, 3 | 100% по файлу |
| [FitGy/Services/NutritionService/DishClassification.cs](../FitGy/Services/NutritionService/DishClassification.cs) | `DishClassification` | Реализация этапа пригодность рецептов для персонального плана. [Kind](../FitGy/Services/NutritionService/DishClassification.cs#L7), [MealTypes](../FitGy/Services/NutritionService/DishClassification.cs#L28), [Role](../FitGy/Services/NutritionService/DishClassification.cs#L38) | уроки 4.1 · [S039](#s039) | 4 | 100% по файлу |
| [FitGy/Services/NutritionService/IngredientWeightService.cs](../FitGy/Services/NutritionService/IngredientWeightService.cs) | `IngredientWeightService` | Реализация этапа пересчёт ингредиентов и кбжу рецепта. [GetAverageWeightInGramsAsync](../FitGy/Services/NutritionService/IngredientWeightService.cs#L17), [NormalizeUnit](../FitGy/Services/NutritionService/IngredientWeightService.cs#L66) | [S034](#s034) · уроки 3.3 | 3 | 100% по файлу |
| [FitGy/Services/NutritionService/MealPlanBuilder.cs](../FitGy/Services/NutritionService/MealPlanBuilder.cs) | `MealPlanBuilder`, `Slot`, `Component`, `Choice`, `Menu`, `Selection`, `Result` | Реализация этапа подбор меню и порций. [Build](../FitGy/Services/NutritionService/MealPlanBuilder.cs#L14), [ChooseMenu](../FitGy/Services/NutritionService/MealPlanBuilder.cs#L65), [Kind](../FitGy/Services/NutritionService/MealPlanBuilder.cs#L109), [Components](../FitGy/Services/NutritionService/MealPlanBuilder.cs#L112), [Diverse](../FitGy/Services/NutritionService/MealPlanBuilder.cs#L152), [PreferenceCost](../FitGy/Services/NutritionService/MealPlanBuilder.cs#L161), [SelectDrink](../FitGy/Services/NutritionService/MealPlanBuilder.cs#L166), [Portions](../FitGy/Services/NutritionService/MealPlanBuilder.cs#L179), [ImproveDay](../FitGy/Services/NutritionService/MealPlanBuilder.cs#L201), [Slots](../FitGy/Services/NutritionService/MealPlanBuilder.cs#L230), [Distance](../FitGy/Services/NutritionService/MealPlanBuilder.cs#L238), [Delta](../FitGy/Services/NutritionService/MealPlanBuilder.cs#L242), [Scale](../FitGy/Services/NutritionService/MealPlanBuilder.cs#L243), [Add](../FitGy/Services/NutritionService/MealPlanBuilder.cs#L245), [Subtract](../FitGy/Services/NutritionService/MealPlanBuilder.cs#L247) | [S040](#s040) · уроки 4.2 | 4 | 100% по файлу |
| [FitGy/Services/NutritionService/MealPlanResponseService.cs](../FitGy/Services/NutritionService/MealPlanResponseService.cs) | `MealPlanResponseService` | Реализация этапа генерация, идемпотентность и чтение плана. [From](../FitGy/Services/NutritionService/MealPlanResponseService.cs#L8), [ToDish](../FitGy/Services/NutritionService/MealPlanResponseService.cs#L80), [GetBalanceWarnings](../FitGy/Services/NutritionService/MealPlanResponseService.cs#L140), [IsOutside](../FitGy/Services/NutritionService/MealPlanResponseService.cs#L173) | уроки 4.3 · [S041](#s041), [S042](#s042), [S043](#s043), [S044](#s044), [S045](#s045) и остальные из этих уроков | 4 | 100% по файлу |
| [FitGy/Services/NutritionService/MealSnapshotHydrator.cs](../FitGy/Services/NutritionService/MealSnapshotHydrator.cs) | `MealSnapshotHydrator` | Реализация этапа генерация, идемпотентность и чтение плана, редактирование содержимого и отметки приёма, покупки, csv и отчёт по плану. [LoadPlanItemsAsync](../FitGy/Services/NutritionService/MealSnapshotHydrator.cs#L9), [HydrateForEditAsync](../FitGy/Services/NutritionService/MealSnapshotHydrator.cs#L33), [HydrateItemsAsync](../FitGy/Services/NutritionService/MealSnapshotHydrator.cs#L45) | уроки 4.3, 4.4, 4.5 · [S041](#s041), [S042](#s042), [S043](#s043), [S044](#s044), [S045](#s045) и остальные из этих уроков | 4 | 100% по файлу |
| [FitGy/Services/NutritionService/MealSnapshotService.cs](../FitGy/Services/NutritionService/MealSnapshotService.cs) | `MealItemSnapshot`, `MealSnapshotService` | Реализация этапа генерация, идемпотентность и чтение плана, редактирование содержимого и отметки приёма. [Apply](../FitGy/Services/NutritionService/MealSnapshotService.cs#L11), [CreateSnapshot](../FitGy/Services/NutritionService/MealSnapshotService.cs#L41), [AddIngredients](../FitGy/Services/NutritionService/MealSnapshotService.cs#L58), [ReplaceIngredientsAsync](../FitGy/Services/NutritionService/MealSnapshotService.cs#L65), [Nutrition](../FitGy/Services/NutritionService/MealSnapshotService.cs#L72), [Sum](../FitGy/Services/NutritionService/MealSnapshotService.cs#L77) | [S041](#s041) · уроки 4.3, 4.4 | 4 | 100% по файлу |
| [FitGy/Services/NutritionService/NutritionProgressService.cs](../FitGy/Services/NutritionService/NutritionProgressService.cs) | `NutritionProgressService`, `DayReport`, `Report`, `MealRow`, `ItemRow` | Реализация этапа прогресс тренировок, рекорды и история питания, сводка главной страницы. [GetAsync](../FitGy/Services/NutritionService/NutritionProgressService.cs#L24); локальные: `Values` | уроки 8.2, 8.3 · [S156](#s156), [S157](#s157), [S158](#s158), [S159](#s159), [S160](#s160) | 8 | 100% по файлу |
| [FitGy/Services/NutritionService/NutritionReportService.cs](../FitGy/Services/NutritionService/NutritionReportService.cs) | `ShoppingProduct`, `ShoppingReport`, `ConsumptionReport`, `NutritionReportService` | Реализация этапа покупки, csv и отчёт по плану. [Shopping](../FitGy/Services/NutritionService/NutritionReportService.cs#L12), [Statistics](../FitGy/Services/NutritionService/NutritionReportService.cs#L36), [Csv](../FitGy/Services/NutritionService/NutritionReportService.cs#L46); локальные: `Cell` | уроки 4.5 · [S059](#s059), [S060](#s060), [S061](#s061) | 4 | 100% по файлу |
| [FitGy/Services/NutritionService/RecipeNutritionService.cs](../FitGy/Services/NutritionService/RecipeNutritionService.cs) | `RecipeIngredientDetails`, `RecipeComposition`, `RecipeNutritionService`, `NutritionValues`, `MissingIngredient`, `RecipeNutritionResult` | Реализация этапа пересчёт ингредиентов и кбжу рецепта. [CalculateAsync](../FitGy/Services/NutritionService/RecipeNutritionService.cs#L24), [LoadAsync](../FitGy/Services/NutritionService/RecipeNutritionService.cs#L32), [LoadIngredientsAsync](../FitGy/Services/NutritionService/RecipeNutritionService.cs#L41), [CalculateAsync](../FitGy/Services/NutritionService/RecipeNutritionService.cs#L52) | уроки 3.3 · [S034](#s034), [S035](#s035) | 3 | 100% по файлу |
| [FitGy/Services/NutritionService/RecipePlanningService.cs](../FitGy/Services/NutritionService/RecipePlanningService.cs) | `PlanningIngredient`, `PlanningRecipe`, `RecipePlanningService` | Реализация этапа пригодность рецептов для персонального плана. [Allows](../FitGy/Services/NutritionService/RecipePlanningService.cs#L26), [GetCandidatesAsync](../FitGy/Services/NutritionService/RecipePlanningService.cs#L38), [GetCandidateAsync](../FitGy/Services/NutritionService/RecipePlanningService.cs#L58), [LoadTeaAsync](../FitGy/Services/NutritionService/RecipePlanningService.cs#L73), [Prepare](../FitGy/Services/NutritionService/RecipePlanningService.cs#L89) | уроки 4.1 · [S039](#s039) | 4 | 100% по файлу |
| [FitGy/Services/WorkoutService/ExerciseSelectionService.cs](../FitGy/Services/WorkoutService/ExerciseSelectionService.cs) | `ExerciseSelectionService`, `Pattern`, `Candidate`, `MuscleGroupLink` | Реализация этапа отбор упражнений для генератора, схема программы, подбор по слотам и дозирование. [Level](../FitGy/Services/WorkoutService/ExerciseSelectionService.cs#L18), [Normalize](../FitGy/Services/WorkoutService/ExerciseSelectionService.cs#L26), [ReadExclusions](../FitGy/Services/WorkoutService/ExerciseSelectionService.cs#L28), [HasEquipment](../FitGy/Services/WorkoutService/ExerciseSelectionService.cs#L44), [GetCandidatesAsync](../FitGy/Services/WorkoutService/ExerciseSelectionService.cs#L47), [CanonicalName](../FitGy/Services/WorkoutService/ExerciseSelectionService.cs#L105), [GetGroups](../FitGy/Services/WorkoutService/ExerciseSelectionService.cs#L118), [NeedsBench](../FitGy/Services/WorkoutService/ExerciseSelectionService.cs#L131), [Classify](../FitGy/Services/WorkoutService/ExerciseSelectionService.cs#L136), [Label](../FitGy/Services/WorkoutService/ExerciseSelectionService.cs#L165), [IsCompound](../FitGy/Services/WorkoutService/ExerciseSelectionService.cs#L183) | [S106](#s106) · уроки 6.1, 6.2 | 6 | 100% по файлу |
| [FitGy/Services/WorkoutService/WorkoutCalendarService.cs](../FitGy/Services/WorkoutService/WorkoutCalendarService.cs) | `WorkoutCalendarService`, `CalendarDay`, `CalendarResponse` | Реализация этапа тренировочная анкета и календарь. [Preview](../FitGy/Services/WorkoutService/WorkoutCalendarService.cs#L33), [Preview](../FitGy/Services/WorkoutService/WorkoutCalendarService.cs#L36), [FromSavedProgram](../FitGy/Services/WorkoutService/WorkoutCalendarService.cs#L61), [FromSavedProgram](../FitGy/Services/WorkoutService/WorkoutCalendarService.cs#L69), [Build](../FitGy/Services/WorkoutService/WorkoutCalendarService.cs#L95) | уроки 5.3 · [S087](#s087), [S088](#s088), [S089](#s089), [S090](#s090) | 5 | 100% по файлу |
| [FitGy/Services/WorkoutService/WorkoutCompletionService.cs](../FitGy/Services/WorkoutService/WorkoutCompletionService.cs) | `WorkoutCompletionService`, `CompletionResponse`, `CompletionException` | Реализация этапа интерактивная запись, подмена, завершение и быстрые отметки. [Response](../FitGy/Services/WorkoutService/WorkoutCompletionService.cs#L19), [MarkQuickAsync](../FitGy/Services/WorkoutService/WorkoutCompletionService.cs#L22), [UndoQuickAsync](../FitGy/Services/WorkoutService/WorkoutCompletionService.cs#L63) | уроки 7.3 · [S143](#s143), [S144](#s144), [S145](#s145), [S146](#s146), [S147](#s147) | 7 | 100% по файлу |
| [FitGy/Services/WorkoutService/WorkoutEditingService.cs](../FitGy/Services/WorkoutService/WorkoutEditingService.cs) | `WorkoutEditingService`, `ExerciseCard`, `WorkoutCard`, `Alternative`, `ChangeExerciseRequest`, `ExerciseOrderRequest`, `ProgressionTargets`, `ChangeLoadRequest`, `RescheduleRequest`, `SkipRequest`, `EditError` | Реализация этапа редактирование тренировки и перенос пропущенных занятий. [NotFound](../FitGy/Services/WorkoutService/WorkoutEditingService.cs#L30), [Conflict](../FitGy/Services/WorkoutService/WorkoutEditingService.cs#L31), [Invalid](../FitGy/Services/WorkoutService/WorkoutEditingService.cs#L32), [ReadMatchingExclusionsAsync](../FitGy/Services/WorkoutService/WorkoutEditingService.cs#L34), [GetCardAsync](../FitGy/Services/WorkoutService/WorkoutEditingService.cs#L46), [GetAlternativesAsync](../FitGy/Services/WorkoutService/WorkoutEditingService.cs#L73), [LockEditableWorkoutAsync](../FitGy/Services/WorkoutService/WorkoutEditingService.cs#L123), [HasStartedAsync](../FitGy/Services/WorkoutService/WorkoutEditingService.cs#L131), [SetSkippedAsync](../FitGy/Services/WorkoutService/WorkoutEditingService.cs#L135), [ChangeLoadAsync](../FitGy/Services/WorkoutService/WorkoutEditingService.cs#L147), [ReplaceExerciseAsync](../FitGy/Services/WorkoutService/WorkoutEditingService.cs#L184), [AddExerciseAsync](../FitGy/Services/WorkoutService/WorkoutEditingService.cs#L209), [RemoveExerciseAsync](../FitGy/Services/WorkoutService/WorkoutEditingService.cs#L239), [ReorderAsync](../FitGy/Services/WorkoutService/WorkoutEditingService.cs#L253), [RescheduleAsync](../FitGy/Services/WorkoutService/WorkoutEditingService.cs#L275) | уроки 6.4 · [S110](#s110), [S111](#s111), [S112](#s112), [S113](#s113), [S114](#s114) и остальные из этих уроков | 6 | 100% по файлу |
| [FitGy/Services/WorkoutService/WorkoutGenerationService.cs](../FitGy/Services/WorkoutService/WorkoutGenerationService.cs) | `WorkoutGenerationService`, `PlannedExercise`, `PlannedDay`, `GroupVolume`, `WeeklyVolume`, `PreviewResponse`, `GenerateResult`, `GenerationException` | Реализация этапа отбор упражнений для генератора, схема программы, подбор по слотам и дозирование, предпросмотр и атомарное сохранение программы. [SupportsScheme](../FitGy/Services/WorkoutService/WorkoutGenerationService.cs#L29), [PreviewAsync](../FitGy/Services/WorkoutService/WorkoutGenerationService.cs#L32), [GenerateAsync](../FitGy/Services/WorkoutService/WorkoutGenerationService.cs#L60) | уроки 6.1, 6.2, 6.3 · [S106](#s106), [S107](#s107), [S108](#s108), [S109](#s109) | 6 | 100% по файлу |
| [FitGy/Services/WorkoutService/WorkoutLiveService.cs](../FitGy/Services/WorkoutService/WorkoutLiveService.cs) | `WorkoutLiveService`, `LiveException`, `SetInput`, `RestInput`, `ReplacementInput`, `FinishInput` | Реализация этапа интерактивная сессия: восстановление, пауза и отдых, интерактивная запись, подмена, завершение и быстрые отметки. [Invalid](../FitGy/Services/WorkoutService/WorkoutLiveService.cs#L21), [Conflict](../FitGy/Services/WorkoutService/WorkoutLiveService.cs#L22), [NotFound](../FitGy/Services/WorkoutService/WorkoutLiveService.cs#L23), [EnsureActive](../FitGy/Services/WorkoutService/WorkoutLiveService.cs#L26), [EnsureRunning](../FitGy/Services/WorkoutService/WorkoutLiveService.cs#L32), [ElapsedSeconds](../FitGy/Services/WorkoutService/WorkoutLiveService.cs#L39), [ActiveSeconds](../FitGy/Services/WorkoutService/WorkoutLiveService.cs#L42), [Summary](../FitGy/Services/WorkoutService/WorkoutLiveService.cs#L48), [GetWorkoutState](../FitGy/Services/WorkoutService/WorkoutLiveService.cs#L60), [StartOrRestore](../FitGy/Services/WorkoutService/WorkoutLiveService.cs#L102), [Pause](../FitGy/Services/WorkoutService/WorkoutLiveService.cs#L132), [Resume](../FitGy/Services/WorkoutService/WorkoutLiveService.cs#L144), [StartRest](../FitGy/Services/WorkoutService/WorkoutLiveService.cs#L156), [StopRest](../FitGy/Services/WorkoutService/WorkoutLiveService.cs#L173), [UpsertSet](../FitGy/Services/WorkoutService/WorkoutLiveService.cs#L185), [ReplaceExercise](../FitGy/Services/WorkoutService/WorkoutLiveService.cs#L228), [Finish](../FitGy/Services/WorkoutService/WorkoutLiveService.cs#L277) | уроки 7.2, 7.3 · [S137](#s137), [S138](#s138), [S139](#s139), [S140](#s140), [S141](#s141) и остальные из этих уроков | 7 | 100% по файлу |
| [FitGy/Services/WorkoutService/WorkoutPlanBuilder.cs](../FitGy/Services/WorkoutService/WorkoutPlanBuilder.cs) | `WorkoutPlanBuilder`, `Focus`, `DayTemplate` | Реализация этапа схема программы, подбор по слотам и дозирование. [Build](../FitGy/Services/WorkoutService/WorkoutPlanBuilder.cs#L18), [BuildScheme](../FitGy/Services/WorkoutService/WorkoutPlanBuilder.cs#L79), [UpperLower](../FitGy/Services/WorkoutService/WorkoutPlanBuilder.cs#L121), [PushPullLegs](../FitGy/Services/WorkoutService/WorkoutPlanBuilder.cs#L131), [Previous](../FitGy/Services/WorkoutService/WorkoutPlanBuilder.cs#L140), [Next](../FitGy/Services/WorkoutService/WorkoutPlanBuilder.cs#L141), [Title](../FitGy/Services/WorkoutService/WorkoutPlanBuilder.cs#L143), [Slots](../FitGy/Services/WorkoutService/WorkoutPlanBuilder.cs#L154), [SelectExercises](../FitGy/Services/WorkoutService/WorkoutPlanBuilder.cs#L176), [Exercise](../FitGy/Services/WorkoutService/WorkoutPlanBuilder.cs#L223), [EstimateSeconds](../FitGy/Services/WorkoutService/WorkoutPlanBuilder.cs#L231), [WarmupMinutes](../FitGy/Services/WorkoutService/WorkoutPlanBuilder.cs#L234), [WarmupText](../FitGy/Services/WorkoutService/WorkoutPlanBuilder.cs#L236), [Warnings](../FitGy/Services/WorkoutService/WorkoutPlanBuilder.cs#L240), [CountVolume](../FitGy/Services/WorkoutService/WorkoutPlanBuilder.cs#L261); локальные: `IsBetweenTrainingDays` | [S107](#s107) · уроки 6.2 | 6 | 100% по файлу |
| [FitGy/Services/WorkoutService/WorkoutProgramPeriod.cs](../FitGy/Services/WorkoutService/WorkoutProgramPeriod.cs) | `WorkoutProgramPeriod` | Реализация этапа ручные программы, тренировки и строки плана, предпросмотр и атомарное сохранение программы. [LockAsync](../FitGy/Services/WorkoutService/WorkoutProgramPeriod.cs#L10), [IsOccupiedAsync](../FitGy/Services/WorkoutService/WorkoutProgramPeriod.cs#L13) | уроки 5.4, 6.3 · [S091](#s091), [S092](#s092), [S093](#s093), [S094](#s094), [S095](#s095) и остальные из этих уроков | 5, 6 | 100% по файлу |
| [FitGy/Services/WorkoutService/WorkoutProgressionRules.cs](../FitGy/Services/WorkoutService/WorkoutProgressionRules.cs) | `WorkoutProgressionRules`, `Prescription` | Реализация этапа схема программы, подбор по слотам и дозирование, рекомендации по прогрессии и подготовка к занятию. [SupportsGoal](../FitGy/Services/WorkoutService/WorkoutProgressionRules.cs#L9), [For](../FitGy/Services/WorkoutService/WorkoutProgressionRules.cs#L12) | уроки 6.2, 7.4 · [S107](#s107), [S148](#s148), [S149](#s149) | 6, 7 | 100% по файлу |
| [FitGy/Services/WorkoutService/WorkoutProgressionService.cs](../FitGy/Services/WorkoutService/WorkoutProgressionService.cs) | `WorkoutProgressionService`, `Recommendation`, `PlannedLoad`, `CompletedSet` | Реализация этапа рекомендации по прогрессии и подготовка к занятию. [GetAsync](../FitGy/Services/WorkoutService/WorkoutProgressionService.cs#L17), [Keep](../FitGy/Services/WorkoutService/WorkoutProgressionService.cs#L110), [Assess](../FitGy/Services/WorkoutService/WorkoutProgressionService.cs#L114), [PreparationAsync](../FitGy/Services/WorkoutService/WorkoutProgressionService.cs#L142) | уроки 7.4 · [S148](#s148), [S149](#s149) | 7 | 100% по файлу |
| [FitGy/Services/WorkoutService/WorkoutRecoveryService.cs](../FitGy/Services/WorkoutService/WorkoutRecoveryService.cs) | `WorkoutRecoveryService`, `MissedWorkout` | Реализация этапа редактирование тренировки и перенос пропущенных занятий. [GetMissedAsync](../FitGy/Services/WorkoutService/WorkoutRecoveryService.cs#L11), [RescheduleMissedAsync](../FitGy/Services/WorkoutService/WorkoutRecoveryService.cs#L50) | уроки 6.4 · [S110](#s110), [S111](#s111), [S112](#s112), [S113](#s113), [S114](#s114) и остальные из этих уроков | 6 | 100% по файлу |
| [FitGy/Services/WorkoutService/WorkoutSchedulingService.cs](../FitGy/Services/WorkoutService/WorkoutSchedulingService.cs) | `WorkoutSchedulingService` | Реализация этапа тренировочная анкета и календарь. [IsValidStartDate](../FitGy/Services/WorkoutService/WorkoutSchedulingService.cs#L10), [IsSupportedProgramPeriod](../FitGy/Services/WorkoutService/WorkoutSchedulingService.cs#L14), [IsoDayOfWeek](../FitGy/Services/WorkoutService/WorkoutSchedulingService.cs#L20), [Schedule](../FitGy/Services/WorkoutService/WorkoutSchedulingService.cs#L26), [Schedule](../FitGy/Services/WorkoutService/WorkoutSchedulingService.cs#L29) | уроки 5.3 · [S087](#s087), [S088](#s088), [S089](#s089), [S090](#s090) | 5 | 100% по файлу |
| [FitGy/Services/WorkoutService/WorkoutStatisticsService.cs](../FitGy/Services/WorkoutService/WorkoutStatisticsService.cs) | `WorkoutStatisticsService`, `WeekSummary`, `Statistics`, `PersonalRecord`, `ExerciseDay`, `WorkoutRow`, `SessionRow`, `CompletedSetRow` | Реализация этапа прогресс тренировок, рекорды и история питания. [GetStatisticsAsync](../FitGy/Services/WorkoutService/WorkoutStatisticsService.cs#L32), [GetRecordsAsync](../FitGy/Services/WorkoutService/WorkoutStatisticsService.cs#L82), [GetExerciseTrendAsync](../FitGy/Services/WorkoutService/WorkoutStatisticsService.cs#L98), [CompletedSets](../FitGy/Services/WorkoutService/WorkoutStatisticsService.cs#L106); локальные: `Monday` | уроки 8.2 · [S156](#s156), [S157](#s157), [S158](#s158), [S159](#s159) | 8 | 100% по файлу |
| [FitGy/Services/WorkoutService/WorkoutTemplateService.cs](../FitGy/Services/WorkoutService/WorkoutTemplateService.cs) | `WorkoutTemplateService`, `TemplateException`, `CreateRequest`, `CustomExercise`, `CustomRequest`, `ScheduleRequest`, `ScheduledWorkout`, `TemplateItem`, `TemplateDetail` | Реализация этапа шаблоны и планирование по шаблону. [NotFound](../FitGy/Services/WorkoutService/WorkoutTemplateService.cs#L25), [Conflict](../FitGy/Services/WorkoutService/WorkoutTemplateService.cs#L26), [Invalid](../FitGy/Services/WorkoutService/WorkoutTemplateService.cs#L27), [ListAsync](../FitGy/Services/WorkoutService/WorkoutTemplateService.cs#L29), [GetAsync](../FitGy/Services/WorkoutService/WorkoutTemplateService.cs#L40), [CreateAsync](../FitGy/Services/WorkoutService/WorkoutTemplateService.cs#L56), [DeleteAsync](../FitGy/Services/WorkoutService/WorkoutTemplateService.cs#L88), [CreateCustomAsync](../FitGy/Services/WorkoutService/WorkoutTemplateService.cs#L98), [ApplyAsync](../FitGy/Services/WorkoutService/WorkoutTemplateService.cs#L135), [ScheduleAsync](../FitGy/Services/WorkoutService/WorkoutTemplateService.cs#L151), [GetApplicableItemsAsync](../FitGy/Services/WorkoutService/WorkoutTemplateService.cs#L185), [ToPlan](../FitGy/Services/WorkoutService/WorkoutTemplateService.cs#L219) | уроки 6.5 · [S121](#s121), [S122](#s122), [S123](#s123), [S124](#s124), [S125](#s125) и остальные из этих уроков | 6 | 100% по файлу |
| [FitGy/appsettings.Development.json](../FitGy/appsettings.Development.json) | — | Параметры сборки или запуска | уроки 1.1 · [S001](#s001), [S002](#s002), [S003](#s003) | 1 | 100% по файлу |
| [FitGy/appsettings.json](../FitGy/appsettings.json) | — | Параметры сборки или запуска | уроки 1.1 · [S001](#s001), [S002](#s002), [S003](#s003) | 1 | 100% по файлу |
| [FitGy/wwwroot/data/muscle-model.json](../FitGy/wwwroot/data/muscle-model.json) | — | Серверный источник данных модели | уроки 5.2 · [S082](#s082), [S083](#s083), [S084](#s084), [S085](#s085), [S086](#s086) | 5 | 100% по файлу |

### 8.1. Сверка миграций и служебных артефактов

Миграции читаются в порядке идентификаторов. Урок 1.2 использует их для объяснения истории модели, а предметные уроки обращаются к изменению своих таблиц. Средний столбец перечисляет операции, найденные в Up, и указывает наличие ручного SQL. .Designer.cs содержит создаваемые EF метаданные для соответствующего шага.

| Миграция | Что искать в Up | Дизайнер | Урок / покрытие |
| --- | --- | --- | --- |
| [FitGy/Migrations/20261114183105_InitialCreate.cs](../FitGy/Migrations/20261114183105_InitialCreate.cs) | `CreateTable` · `Exercises` | [20261114183105_InitialCreate.Designer.cs](../FitGy/Migrations/20261114183105_InitialCreate.Designer.cs) | 1.2 / история схемы |
| [FitGy/Migrations/20261114184148_AddAllModelsAndIdentity.cs](../FitGy/Migrations/20261114184148_AddAllModelsAndIdentity.cs) | `CreateTable`, `CreateIndex` · `AspNetRoles`, `AspNetUsers`, `Equipment`, `MealPlans`, `MuscleGroups`, `ProductFoods`, `Recepts`, `WorkoutPrograms` | [20261114184148_AddAllModelsAndIdentity.Designer.cs](../FitGy/Migrations/20261114184148_AddAllModelsAndIdentity.Designer.cs) | 1.2 / история схемы |
| [FitGy/Migrations/20261115083815_ProtectWorkoutHistory.cs](../FitGy/Migrations/20261115083815_ProtectWorkoutHistory.cs) | `DropForeignKey`, `AddForeignKey` · `PlanWorkouts`, `WorkoutResults`, `Workouts` | [20261115083815_ProtectWorkoutHistory.Designer.cs](../FitGy/Migrations/20261115083815_ProtectWorkoutHistory.Designer.cs) | 1.2 / история схемы |
| [FitGy/Migrations/20261115091513_ProtectMealHistory.cs](../FitGy/Migrations/20261115091513_ProtectMealHistory.cs) | `DropForeignKey`, `CreateIndex`, `AddForeignKey` · `MealItems`, `Meals` | [20261115091513_ProtectMealHistory.Designer.cs](../FitGy/Migrations/20261115091513_ProtectMealHistory.Designer.cs) | 1.2 / история схемы |
| [FitGy/Migrations/20261115101503_ProtectMuscleGroups.cs](../FitGy/Migrations/20261115101503_ProtectMuscleGroups.cs) | `DropForeignKey`, `AddForeignKey` · `Muscles` | [20261115101503_ProtectMuscleGroups.Designer.cs](../FitGy/Migrations/20261115101503_ProtectMuscleGroups.Designer.cs) | 1.2 / история схемы |
| [FitGy/Migrations/20261115110436_AddMealPlanUserAndMealDate.cs](../FitGy/Migrations/20261115110436_AddMealPlanUserAndMealDate.cs) | `AddColumn`, `Sql`, `AlterColumn`, `CreateIndex`, `AddForeignKey` · `Meals`, `MealPlans` | [20261115110436_AddMealPlanUserAndMealDate.Designer.cs](../FitGy/Migrations/20261115110436_AddMealPlanUserAndMealDate.Designer.cs) | 1.2 / история схемы |
| [FitGy/Migrations/20261115120613_AddRecipeIngredientsAndMealItemRecipe.cs](../FitGy/Migrations/20261115120613_AddRecipeIngredientsAndMealItemRecipe.cs) | `AlterColumn`, `AddColumn`, `CreateTable`, `CreateIndex`, `AddForeignKey`, `Sql` · `MealItems`, `RecipeIngredients` | [20261115120613_AddRecipeIngredientsAndMealItemRecipe.Designer.cs](../FitGy/Migrations/20261115120613_AddRecipeIngredientsAndMealItemRecipe.Designer.cs) | 1.2 / история схемы |
| [FitGy/Migrations/20261115122701_AddReceptSourceLink.cs](../FitGy/Migrations/20261115122701_AddReceptSourceLink.cs) | `AddColumn`, `CreateIndex` · `Recepts` | [20261115122701_AddReceptSourceLink.Designer.cs](../FitGy/Migrations/20261115122701_AddReceptSourceLink.Designer.cs) | 1.2 / история схемы |
| [FitGy/Migrations/20261115122843_AddReceptSourceCategory.cs](../FitGy/Migrations/20261115122843_AddReceptSourceCategory.cs) | `AddColumn` · `Recepts` | [20261115122843_AddReceptSourceCategory.Designer.cs](../FitGy/Migrations/20261115122843_AddReceptSourceCategory.Designer.cs) | 1.2 / история схемы |
| [FitGy/Migrations/20261115130025_AddRecipeIngredientName.cs](../FitGy/Migrations/20261115130025_AddRecipeIngredientName.cs) | `AddColumn` · `RecipeIngredients` | [20261115130025_AddRecipeIngredientName.Designer.cs](../FitGy/Migrations/20261115130025_AddRecipeIngredientName.Designer.cs) | 1.2 / история схемы |
| [FitGy/Migrations/20261115132748_AddIngredientProductMappings.cs](../FitGy/Migrations/20261115132748_AddIngredientProductMappings.cs) | `CreateTable`, `CreateIndex` · `IngredientProductMappings` | [20261115132748_AddIngredientProductMappings.Designer.cs](../FitGy/Migrations/20261115132748_AddIngredientProductMappings.Designer.cs) | 1.2 / история схемы |
| [FitGy/Migrations/20261116192309_AddRecipeNutritionCalculation.cs](../FitGy/Migrations/20261116192309_AddRecipeNutritionCalculation.cs) | `AddColumn`, `CreateTable`, `AddCheckConstraint`, `CreateIndex` · `Recepts`, `ProductUnitConversions`, `RecipeNutritionCalculations` | [20261116192309_AddRecipeNutritionCalculation.Designer.cs](../FitGy/Migrations/20261116192309_AddRecipeNutritionCalculation.Designer.cs) | 1.2 / история схемы |
| [FitGy/Migrations/20261116194648_AddProductUnitConversionMetadata.cs](../FitGy/Migrations/20261116194648_AddProductUnitConversionMetadata.cs) | `AddColumn` · `ProductUnitConversions` | [20261116194648_AddProductUnitConversionMetadata.Designer.cs](../FitGy/Migrations/20261116194648_AddProductUnitConversionMetadata.Designer.cs) | 1.2 / история схемы |
| [FitGy/Migrations/20261117133311_SyncRecipeIngredientRanges.cs](../FitGy/Migrations/20261117133311_SyncRecipeIngredientRanges.cs) | `Sql` | [20261117133311_SyncRecipeIngredientRanges.Designer.cs](../FitGy/Migrations/20261117133311_SyncRecipeIngredientRanges.Designer.cs) | 1.2 / история схемы |
| [FitGy/Migrations/20261117151329_AddPersonalNutritionSettings.cs](../FitGy/Migrations/20261117151329_AddPersonalNutritionSettings.cs) | `AddColumn`, `CreateTable` · `ProfileUsers`, `NutritionSettings` | [20261117151329_AddPersonalNutritionSettings.Designer.cs](../FitGy/Migrations/20261117151329_AddPersonalNutritionSettings.Designer.cs) | 1.2 / история схемы |
| [FitGy/Migrations/20261117152353_AddRecipePlanningReview.cs](../FitGy/Migrations/20261117152353_AddRecipePlanningReview.cs) | `CreateTable` · `RecipePlanningReviews` | [20261117152353_AddRecipePlanningReview.Designer.cs](../FitGy/Migrations/20261117152353_AddRecipePlanningReview.Designer.cs) | 1.2 / история схемы |
| [FitGy/Migrations/20261117153142_AddMealItemNutritionSnapshot.cs](../FitGy/Migrations/20261117153142_AddMealItemNutritionSnapshot.cs) | `AddColumn` · `MealItems` | [20261117153142_AddMealItemNutritionSnapshot.Designer.cs](../FitGy/Migrations/20261117153142_AddMealItemNutritionSnapshot.Designer.cs) | 1.2 / история схемы |
| [FitGy/Migrations/20261117153907_AddMealConsumptionStatus.cs](../FitGy/Migrations/20261117153907_AddMealConsumptionStatus.cs) | `AddColumn`, `AddCheckConstraint` · `Meals` | [20261117153907_AddMealConsumptionStatus.Designer.cs](../FitGy/Migrations/20261117153907_AddMealConsumptionStatus.Designer.cs) | 1.2 / история схемы |
| [FitGy/Migrations/20261117175429_AddWorkoutProgramOwner.cs](../FitGy/Migrations/20261117175429_AddWorkoutProgramOwner.cs) | `AddColumn`, `Sql`, `AlterColumn`, `CreateIndex`, `AddForeignKey` · `WorkoutPrograms` | [20261117175429_AddWorkoutProgramOwner.Designer.cs](../FitGy/Migrations/20261117175429_AddWorkoutProgramOwner.Designer.cs) | 1.2 / история схемы |
| [FitGy/Migrations/20261117190656_ExtendPlanWorkoutFields.cs](../FitGy/Migrations/20261117190656_ExtendPlanWorkoutFields.cs) | `DropIndex`, `AlterColumn`, `AddColumn`, `CreateIndex` · `PlanWorkouts` | [20261117190656_ExtendPlanWorkoutFields.Designer.cs](../FitGy/Migrations/20261117190656_ExtendPlanWorkoutFields.Designer.cs) | 1.2 / история схемы |
| [FitGy/Migrations/20261117191329_AddWorkoutSessions.cs](../FitGy/Migrations/20261117191329_AddWorkoutSessions.cs) | `CreateTable`, `CreateIndex` · `WorkoutSessions` | [20261117191329_AddWorkoutSessions.Designer.cs](../FitGy/Migrations/20261117191329_AddWorkoutSessions.Designer.cs) | 1.2 / история схемы |
| [FitGy/Migrations/20261117191437_AddWorkoutSets.cs](../FitGy/Migrations/20261117191437_AddWorkoutSets.cs) | `CreateTable`, `CreateIndex` · `WorkoutSets` | [20261117191437_AddWorkoutSets.Designer.cs](../FitGy/Migrations/20261117191437_AddWorkoutSets.Designer.cs) | 1.2 / история схемы |
| [FitGy/Migrations/20261117192043_LinkWorkoutResultsToSessions.cs](../FitGy/Migrations/20261117192043_LinkWorkoutResultsToSessions.cs) | `AddColumn`, `CreateIndex`, `AddForeignKey` · `WorkoutResults` | [20261117192043_LinkWorkoutResultsToSessions.Designer.cs](../FitGy/Migrations/20261117192043_LinkWorkoutResultsToSessions.Designer.cs) | 1.2 / история схемы |
| [FitGy/Migrations/20261117192854_PreventDuplicateSessionExerciseResults.cs](../FitGy/Migrations/20261117192854_PreventDuplicateSessionExerciseResults.cs) | `DropIndex`, `CreateIndex` · `WorkoutResults` | [20261117192854_PreventDuplicateSessionExerciseResults.Designer.cs](../FitGy/Migrations/20261117192854_PreventDuplicateSessionExerciseResults.Designer.cs) | 1.2 / история схемы |
| [FitGy/Migrations/20261117195912_ExtendExerciseCatalog.cs](../FitGy/Migrations/20261117195912_ExtendExerciseCatalog.cs) | `AlterColumn`, `AddColumn`, `CreateTable`, `CreateIndex` · `Exercises`, `ExerciseEquipments`, `ExerciseMuscles` | [20261117195912_ExtendExerciseCatalog.Designer.cs](../FitGy/Migrations/20261117195912_ExtendExerciseCatalog.Designer.cs) | 1.2 / история схемы |
| [FitGy/Migrations/20261117200516_ddrainingettings.cs](../FitGy/Migrations/20261117200516_ddrainingettings.cs) | `CreateTable` · `TrainingSettings` | [20261117200516_ddrainingettings.Designer.cs](../FitGy/Migrations/20261117200516_ddrainingettings.Designer.cs) | 1.2 / история схемы |
| [FitGy/Migrations/20261117202547_AddWorkoutCompletionMode.cs](../FitGy/Migrations/20261117202547_AddWorkoutCompletionMode.cs) | `AddColumn`, `AddCheckConstraint` · `WorkoutSessions` | [20261117202547_AddWorkoutCompletionMode.Designer.cs](../FitGy/Migrations/20261117202547_AddWorkoutCompletionMode.Designer.cs) | 1.2 / история схемы |
| [FitGy/Migrations/20261118062717_AddWorkoutLiveMode.cs](../FitGy/Migrations/20261118062717_AddWorkoutLiveMode.cs) | `AddColumn`, `AddCheckConstraint` · `WorkoutSessions` | [20261118062717_AddWorkoutLiveMode.Designer.cs](../FitGy/Migrations/20261118062717_AddWorkoutLiveMode.Designer.cs) | 1.2 / история схемы |
| [FitGy/Migrations/20261118064041_AddWorkoutTemplates.cs](../FitGy/Migrations/20261118064041_AddWorkoutTemplates.cs) | `CreateTable`, `CreateIndex` · `WorkoutTemplates`, `WorkoutTemplateExercises` | [20261118064041_AddWorkoutTemplates.Designer.cs](../FitGy/Migrations/20261118064041_AddWorkoutTemplates.Designer.cs) | 1.2 / история схемы |
| [FitGy/Migrations/20261118065219_AddMuscleModelMappings.cs](../FitGy/Migrations/20261118065219_AddMuscleModelMappings.cs) | `CreateTable`, `CreateIndex` · `MuscleModelMappings` | [20261118065219_AddMuscleModelMappings.Designer.cs](../FitGy/Migrations/20261118065219_AddMuscleModelMappings.Designer.cs) | 1.2 / история схемы |
| [FitGy/Migrations/20261118072830_AddBodyMeasurements.cs](../FitGy/Migrations/20261118072830_AddBodyMeasurements.cs) | `CreateTable`, `CreateIndex` · `BodyMeasurements` | [20261118072830_AddBodyMeasurements.Designer.cs](../FitGy/Migrations/20261118072830_AddBodyMeasurements.Designer.cs) | 1.2 / история схемы |
| [FitGy/Migrations/20261118081535_AddTrainingLocation.cs](../FitGy/Migrations/20261118081535_AddTrainingLocation.cs) | `AddColumn`, `AddCheckConstraint` · `TrainingSettings` | [20261118081535_AddTrainingLocation.Designer.cs](../FitGy/Migrations/20261118081535_AddTrainingLocation.Designer.cs) | 1.2 / история схемы |
| [FitGy/Migrations/20261119110635_AddPersonalPantry.cs](../FitGy/Migrations/20261119110635_AddPersonalPantry.cs) | `CreateTable`, `CreateIndex` · `PantryItems` | [20261119110635_AddPersonalPantry.Designer.cs](../FitGy/Migrations/20261119110635_AddPersonalPantry.Designer.cs) | 1.2 / история схемы |
| [FitGy/Migrations/20261121130145_AddWorkoutPrescriptions.cs](../FitGy/Migrations/20261121130145_AddWorkoutPrescriptions.cs) | `AddColumn` · `WorkoutSets`, `Workouts`, `PlanWorkouts` | [20261121130145_AddWorkoutPrescriptions.Designer.cs](../FitGy/Migrations/20261121130145_AddWorkoutPrescriptions.Designer.cs) | 1.2 / история схемы |
| [FitGy/Migrations/20261122093735_ProtectTrainingAndNutritionHistory.cs](../FitGy/Migrations/20261122093735_ProtectTrainingAndNutritionHistory.cs) | `DropForeignKey`, `DropIndex`, `AddColumn`, `Sql`, `AddUniqueConstraint`, `AddCheckConstraint`, `CreateIndex`, `AddForeignKey` · `WorkoutResults`, `Workouts`, `PlanWorkouts`, `Meals`, `MealPlans`, `WorkoutPrograms`, `WorkoutSessions`, `WorkoutSets` | [20261122093735_ProtectTrainingAndNutritionHistory.Designer.cs](../FitGy/Migrations/20261122093735_ProtectTrainingAndNutritionHistory.Designer.cs) | 1.2 / история схемы |
| [FitGy/Migrations/20261122094051_PreserveTemplateLoadAndUniqueEmail.cs](../FitGy/Migrations/20261122094051_PreserveTemplateLoadAndUniqueEmail.cs) | `Sql`, `DropIndex`, `AddColumn`, `AddCheckConstraint`, `CreateIndex` · `AspNetUsers`, `WorkoutTemplateExercises` | [20261122094051_PreserveTemplateLoadAndUniqueEmail.Designer.cs](../FitGy/Migrations/20261122094051_PreserveTemplateLoadAndUniqueEmail.Designer.cs) | 1.2 / история схемы |
| [FitGy/Migrations/20261122101308_CorrectExerciseCatalogEntries.cs](../FitGy/Migrations/20261122101308_CorrectExerciseCatalogEntries.cs) | `Sql` | [20261122101308_CorrectExerciseCatalogEntries.Designer.cs](../FitGy/Migrations/20261122101308_CorrectExerciseCatalogEntries.Designer.cs) | 1.2 / история схемы |
| [FitGy/Migrations/20261128202129_RenameMarkedTime.cs](../FitGy/Migrations/20261128202129_RenameMarkedTime.cs) | `RenameColumn` · `Meals`, `MarkedTime` | [20261128202129_RenameMarkedTime.Designer.cs](../FitGy/Migrations/20261128202129_RenameMarkedTime.Designer.cs) | 1.2 / история схемы |
| [FitGy/Migrations/20261129085957_StoreMealItemIngredients.cs](../FitGy/Migrations/20261129085957_StoreMealItemIngredients.cs) | `CreateTable`, `Sql`, `DropColumn`, `CreateIndex` · `MealItemIngredients`, `MealItems` | [20261129085957_StoreMealItemIngredients.Designer.cs](../FitGy/Migrations/20261129085957_StoreMealItemIngredients.Designer.cs) | 1.2 / история схемы |
| [FitGy/Migrations/20261129094321_SimplifyRecipeIngredients.cs](../FitGy/Migrations/20261129094321_SimplifyRecipeIngredients.cs) | `Sql`, `DropColumn` · `RecipeIngredients` | [20261129094321_SimplifyRecipeIngredients.Designer.cs](../FitGy/Migrations/20261129094321_SimplifyRecipeIngredients.Designer.cs) | 1.2 / история схемы |
| [FitGy/Migrations/20261129094749_SimplifyRecipeIngredient.cs](../FitGy/Migrations/20261129094749_SimplifyRecipeIngredient.cs) | `RenameColumn` · `RecipeIngredients`, `Name` | [20261129094749_SimplifyRecipeIngredient.Designer.cs](../FitGy/Migrations/20261129094749_SimplifyRecipeIngredient.Designer.cs) | 1.2 / история схемы |
| [FitGy/Migrations/20261129095723_RemoveRecipeNutritionCalculation.cs](../FitGy/Migrations/20261129095723_RemoveRecipeNutritionCalculation.cs) | `DropTable` · `RecipeNutritionCalculations` | [20261129095723_RemoveRecipeNutritionCalculation.Designer.cs](../FitGy/Migrations/20261129095723_RemoveRecipeNutritionCalculation.Designer.cs) | 1.2 / история схемы |
| [FitGy/Migrations/20261129111825_SimplifyNutritionPreferences.cs](../FitGy/Migrations/20261129111825_SimplifyNutritionPreferences.cs) | `DropColumn`, `Sql`, `AddColumn` · `RecipePlanningReviews`, `ProfileUsers`, `NutritionSettings` | [20261129111825_SimplifyNutritionPreferences.Designer.cs](../FitGy/Migrations/20261129111825_SimplifyNutritionPreferences.Designer.cs) | 1.2 / история схемы |
| [FitGy/Migrations/20261129120732_RenameNutritionCalculatedTime.cs](../FitGy/Migrations/20261129120732_RenameNutritionCalculatedTime.cs) | `RenameColumn` · `NutritionSettings`, `CalculatedTime` | [20261129120732_RenameNutritionCalculatedTime.Designer.cs](../FitGy/Migrations/20261129120732_RenameNutritionCalculatedTime.Designer.cs) | 1.2 / история схемы |
| [FitGy/Migrations/20261129130155_SimplifyProductUnitConversion.cs](../FitGy/Migrations/20261129130155_SimplifyProductUnitConversion.cs) | `DropColumn` · `ProductUnitConversions` | [20261129130155_SimplifyProductUnitConversion.Designer.cs](../FitGy/Migrations/20261129130155_SimplifyProductUnitConversion.Designer.cs) | 1.2 / история схемы |
| [FitGy/Migrations/20261129144252_RemoveRecipePlanningReview.cs](../FitGy/Migrations/20261129144252_RemoveRecipePlanningReview.cs) | `DropTable` · `RecipePlanningReviews` | [20261129144252_RemoveRecipePlanningReview.Designer.cs](../FitGy/Migrations/20261129144252_RemoveRecipePlanningReview.Designer.cs) | 1.2 / история схемы |
| [FitGy/Migrations/FitGyDbContextModelSnapshot.cs](../FitGy/Migrations/FitGyDbContextModelSnapshot.cs) | Итоговая модель и сопоставление с runtime EF | — | 1.2 / актуальная схема |

## 9. Исключённые файлы и проверка полноты

| Файл или группа | Причина |
|---|---|
| `FitGy/wwwroot/**`, кроме `data/muscle-model.json` | Клиентская логика, оформление, медиа и модели. Для сервера разобраны выдача, MIME и чтение JSON. |
| `FitGy/Pages/admin.html` | Разметка. Серверная выдача по роли изучается в уроках 1.1 и 2.4. |
| `calorizator_recipes_full.json` и `product.json` | Файлы данных в Git-корне. Текущее приложение работает с каталогами PostgreSQL; серверный импорт этих файлов в коде не найден. |
| `FitGy/FitGy.rar` и `FitGy/FitGy.csproj.user` | Локальный архив и настройки IDE. Источником актуального кода служит рабочая копия. |
| `bin/`, `obj/`, `.vs/`, `.git/`, `.gitattributes`, `.gitignore` | Артефакты компиляции, IDE и метаданные Git. Git используется для проверки состояния снимка. |
| `Migrations/*.Designer.cs` | Сгенерированные снимки отдельных шагов учтены в инвентаре, самостоятельных уроков по их повторяющемуся коду нет. |

Сверка подтвердила 150 действий контроллеров с 151 зарегистрированными парами маршрутов, включая защищённую выдачу HTML. Действия и маршруты сопоставлены по контроллерам из runtime-метаданных со строками исходников. Minimal endpoint дополнительно сверён по `Program.cs`. Все 131 рукописных C#-файла назначены урокам и вошли в матрицу. Модель из 34 таблиц сопоставлена со snapshot. Вручную проверены расчёты питания, последовательность генерации двух планов, переходы статусов и обработка исторических данных.

**Условие завершения.** Сценарий считается усвоенным, если можно объяснить цепочку, предсказать результат на новом примере и найти место для изменения кода и проверки результата без помощи ИИ.
