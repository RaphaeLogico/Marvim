# Marvim

[![Tests](https://github.com/RaphaeLogico/Marvim/actions/workflows/tests.yml/badge.svg)](https://github.com/RaphaeLogico/Marvim/actions/workflows/tests.yml)

A personal assistant that lives in Telegram and writes to an [Obsidian](https://obsidian.md) vault. Send it a text, a photo or a voice message, and it becomes a Markdown note, a reminder or a shopping list.

Built with C# and .NET 10. The bot speaks Portuguese, and so do the code comments and domain terms.

## What it does

- **Notes.** Any text, image or photo album becomes a Markdown note in the vault's inbox. Hashtags link the note to category hubs.
- **Reminders.** `/lembrete` schedules a reminder with quick buttons or a [date picker Mini App](https://github.com/RaphaeLogico/marvim-miniapp). Reminders that came due while the bot was off are sent when it returns.
- **Shopping lists.** `/compras` adds items, `/lista` shows the lists with buttons to tick them off, and `/feito` closes the list.
- **Receipts.** Send a photo or PDF with `/recibo`. AI reads it, matches it against the shopping list and records the prices paid.
- **Voice.** A voice message is transcribed and turned into a note, a reminder or shopping items.

Receipts and voice always show a preview, and nothing is saved until you confirm.

## Architecture

A .NET Generic Host runs three background services: Telegram long polling, reminder delivery and the bot's command menu. A single handler turns each update into a plain `Resposta` object, and a thin layer sends it to Telegram. That keeps the behaviour testable without a network.

- **The vault is the source of truth.** Reminders are Markdown files with their state in the frontmatter, so they can be read and edited in Obsidian ([ADR 0001](docs/adr/0001-lembretes-persistidos-no-vault.md)). Notes are replaced atomically, so a failure never leaves one half written.
- **At-least-once delivery.** A crash may repeat a reminder, but never lose it.
- **AI only interprets; code decides.** The model returns structured data, and rules such as time zones and past dates live in plain, testable C#.
- **Swappable AI provider.** Gemini and OpenAI sit behind the same interfaces, built on `Microsoft.Extensions.AI` ([ADR 0002](docs/adr/0002-llm-por-microsoft-extensions-ai.md)). Without an API key, everything except receipts and voice still works.
- **Fails fast on bad configuration.** Settings are validated at startup, and the bot refuses to run with a clear message for each problem.
- **Single user.** Messages from any other Telegram account are ignored.

Each feature starts as a written spec split into small tickets, kept in [`.scratch/`](.scratch). Decisions are in [`docs/adr/`](docs/adr) and the domain language is in [`GLOSSARY.md`](GLOSSARY.md). I use AI tools during development.

## Running it

You need the .NET 10 SDK, a Telegram bot token from [@BotFather](https://t.me/BotFather) and a folder to use as the vault.

Create a `.env` file in the repository root:

```ini
TELEGRAM_BOT_TOKEN=your-bot-token
TELEGRAM_ALLOWED_USER_ID=your-telegram-user-id
OBSIDIAN_VAULT_PATH=/path/to/your/vault

# Optional: receipts and voice (Gemini by default)
LLM_API_KEY=your-api-key

# Optional: date picker page, served over HTTPS
TELEGRAM_MINIAPP_URL=https://example.com/marvim-miniapp/
```

Then start the bot:

```bash
dotnet run --project MarvimAssistant
```

## Tests

```bash
dotnet test MarvimAssistant.Tests
```

More than 1,100 xUnit tests run on every push. They cover the bot from incoming message to saved file, with real files in a temporary vault and an injected `TimeProvider` for anything that depends on time. The suite uses fakes for Telegram and the AI, so it needs no keys. The few tests that call a real AI API are skipped unless you opt in. Three tests rely on Windows file locking, so they fail on Linux.

## License

[MIT](LICENSE)
