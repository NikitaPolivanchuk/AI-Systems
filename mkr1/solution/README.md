# commitai

CLI-тулза, яка бере staged-зміни з git, надсилає їх у LLM і повертає готове повідомлення коміту.
Працює з будь-яким API, сумісним з OpenAI (`/chat/completions`): OpenAI, Gemini, Groq, OpenRouter, власний сервер або локальна Ollama.

## Запуск

Потрібні [.NET 10 SDK](https://dotnet.microsoft.com/download) і git у `PATH`.

**Спробувати без ключа й реєстрації** (публічний безкоштовний API, ліміт 1 відповідь на 45 секунд):

```bash
cd mkr1/solution
dotnet run --project src/CommitAi.Cli -- check -p pollinations                    # перевірити зв'язок
dotnet run --project src/CommitAi.Cli -- replay -p pollinations --last 2 --delay 50   # прогнати на двох останніх комітах
```

**Встановити як команду `commitai`:**

```bash
.\install.ps1         # Windows
./install.sh          # Linux / macOS
```

**Користуватися у своєму репозиторії:**

```bash
$env:OPENAI_API_KEY = "..."      # PowerShell; у bash: export OPENAI_API_KEY=...
git add .
commitai                         # чернетка: [A]ccept  [E]dit  [R]egenerate  [Q]uit
```

**Тести** (мережа й ключі не потрібні): `dotnet test`

## Провайдери

| Профіль | Модель за замовчуванням | Ключ |
| --- | --- | --- |
| `openai` (за замовчуванням) | `gpt-6-luna` | `OPENAI_API_KEY` |
| `gemini` | `gemini-3.8-flash` | `GEMINI_API_KEY` |
| `groq` | `openai/gpt-oss-20b` | `GROQ_API_KEY` |
| `openrouter` | `openai/gpt-6-luna` | `OPENROUTER_API_KEY` |
| `pollinations` | `openai-fast` | не потрібен; лише для демо та відкритого коду |
| `ollama` | `qwen3:8b` | не потрібен; код не залишає машину |

```bash
commitai -p groq                                  # інший профіль
commitai -m gpt-6-sol                             # інша модель
commitai -u https://llm.example.com/v1 -m my-model  # будь-який сумісний сервер, ключ у COMMITAI_API_KEY
```

Власні профілі додаються в користувацький конфіг (`commitai init --global`):
`%APPDATA%\commitai\config.json` у Windows, `~/.config/commitai/config.json` в інших системах.

Пріоритет: вбудований профіль < користувацький профіль < `COMMITAI_BASE_URL`, `COMMITAI_MODEL` < опції CLI.
Профіль за замовчуванням задають `defaultProfile` або `COMMITAI_PROFILE`.

## Команди

| Команда | Що робить |
| --- | --- |
| `commitai` | Чернетка з вибором: прийняти, відредагувати в редакторі git, перегенерувати, вийти |
| `commitai --auto` | Комітить одразу. Якщо повідомлення порушує нотацію, коміту не буде (код 3) |
| `commitai --dry-run` | Лише друкує повідомлення в stdout |
| `commitai baseline` | Вимірює час коміту, написаного **вручну** (для порівняння «до / після») |
| `commitai stats` | Підсумок журналу: час до/після, частка прийнятих без правок, токени, вартість |
| `commitai replay` | Генерує повідомлення для вже наявних комітів і порівнює з оригіналами. Репозиторій не змінює |
| `commitai check` | Перевіряє URL, ключ і модель одним коротким запитом |
| `commitai config` | Показує підсумкову конфігурацію (ключ не друкується) |
| `commitai init` | Створює `.commitai.json` і `.commitai-ignore` у репозиторії |

Усі опції: `commitai --help`, `commitai <команда> --help`.

## Налаштування проєкту

`.commitai.json` у корені репозиторію (можна з коментарями):

```json
{
  "notation": {
    "style": "custom",
    "description": "Ticket first: ABC-123: short description",
    "rules": ["Start with the Jira key from the branch name"],
    "examples": ["ABC-12: add inventory stacking"],
    "pattern": "^[A-Z]+-\\d+: .+$",
    "maxSubjectLength": 72,
    "allowBody": false
  },
  "language": "English",
  "ignore": ["dist/"],
  "limits": { "maxTotalChars": 12000, "maxCharsPerFile": 3000, "contextLines": 2 },
  "recentCommitsForStyle": 3
}
```

Вбудовані стилі: `conventional` (за замовчуванням), `gitmoji`, `simple`, `custom`.

`.commitai-ignore` має синтаксис `.gitignore`. Такі файли комітяться як завжди, але модель їх не бачить.
Завжди приховані `.env*`, ключі та сертифікати, lock-файли, `*.min.js`.

## Як це працює

```mermaid
flowchart LR
    A[git diff --cached] --> B[ignore-фільтр]
    B --> D[маскування секретів]
    D --> E[обрізання за лімітами]
    E --> F[промпт + нотація]
    F --> G[LLM]
    G --> H{валідатор}
    H -- порушено, 1 повтор --> G
    H -- ок --> I[людина: A/E/R/Q]
    I --> J[git commit]
    J --> K[(usage.jsonl)]
```

## Безпека

- Перед надсиланням на віддалений сервер програма показує, куди йде diff.
- Відомі формати токенів, паролі в лапках і приватні ключі замінюються на `[REDACTED]`. Це страховка, а не гарантія.
- Адресу провайдера, шлях журналу та вимкнення маскування **не можна** задати з файлів репозиторію: чужий проєкт не перенаправить ваш код на свій сервер.
- Ключ профілю не надсилається на адресу, задану через `--url`.

## Журнал

Кожен запуск дописується в `%LOCALAPPDATA%\commitai\usage.jsonl` (в інших системах `~/.local/share/commitai/usage.jsonl`):
час, токени, вартість, результат і текст повідомлення, без самого diff. Інший шлях: `COMMITAI_LOG`. Вимкнути: `--no-log`.

## Структура

```
src/CommitAi.Core    git, фільтри, нотації, промпт, клієнт LLM, валідація, журнал
src/CommitAi.Cli     команди та інтерфейс терміналу
tests/               xUnit: справжній git у тимчасовій папці, OpenAI SDK проти локального HTTP-сервера
```

| Бібліотека | Для чого |
| --- | --- |
| [Spectre.Console.Cli](https://spectreconsole.net/cli) | команди, опції, довідка, таблиці |
| [Microsoft.Extensions.AI.OpenAI](https://www.nuget.org/packages/Microsoft.Extensions.AI.OpenAI) | офіційний OpenAI SDK за інтерфейсом `IChatClient` |
| [CliWrap](https://github.com/Tyrrrz/CliWrap) | запуск git |
| [Ignore](https://www.nuget.org/packages/Ignore) | синтаксис `.gitignore` |
| [xUnit v3](https://xunit.net) | тести |

Коди виходу: `0` успіх, `1` помилка або скасовано, `2` нема що описувати, `3` `--auto` відхилив повідомлення, `130` Ctrl+C.
