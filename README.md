# Sovereign 10

**Ten nations. One sovereign.**

A full-stack geopolitics strategy game inspired by *Risk*. Pick a real country, face nine AI generals who play to win, and conquer the world. Every war can be watched live by anyone with the link.

**[Play it live: sovereign10.onrender.com](https://sovereign10.onrender.com)**: sign up with any email to start a war.

![.NET 9](https://img.shields.io/badge/.NET-9-512bd4) ![ASP.NET Core](https://img.shields.io/badge/ASP.NET%20Core-Blazor-512bd4) ![SignalR](https://img.shields.io/badge/real--time-SignalR-512bd4) ![MongoDB](https://img.shields.io/badge/MongoDB-Atlas-47a248) ![Gemini](https://img.shields.io/badge/AI-Google%20Gemini-4285f4) ![Tests](https://img.shields.io/badge/tests-180%20xUnit-2e7d32) ![Docker](https://img.shields.io/badge/deploy-Docker%20%2B%20Render-2496ed)

Designed and built by **[Worship Mavuso](https://github.com/mavusoworship)** as a personal project: game design, domain model, AI strategy, front end, back end, database, testing and deployment.

> The site runs on Render's free plan. If it shows a loading screen, wait up to a minute for it to start.

## Highlights

- **AI generals that play to win.** Nine opponents choose moves from exact battle-probability calculations, each with its own personality (Warlord, Fortress, Schemer), and explain every decision in plain language.
- **Generative AI commentary.** Google Gemini writes live sports-style battle commentary and an end-of-war newspaper story, with a template fallback so the game never waits for the AI.
- **Real-time spectating.** SignalR pushes every move to everyone watching a shared link, with a live viewer count.
- **Clean architecture.** Domain-driven game model with an event log, repository pattern, dependency injection, strategy pattern, optimistic concurrency and MongoDB transactions.
- **Secure by design.** BCrypt passwords, rate limiting, antiforgery tokens, a role-based admin dashboard, hashed one-time password-reset tokens, and server-side validation of every move.
- **Tested and continuously deployed.** 180 automated xUnit tests run inside the Docker build; a failing test blocks the release.

---

## Contents

1. [How to play](#how-to-play)
2. [Features](#features)
3. [Technology](#technology)
4. [Architecture](#architecture)
5. [Database design](#database-design)
6. [AI](#ai)
7. [Security](#security)
8. [Running it locally](#running-it-locally)
9. [Tests](#tests)
10. [Deployment](#deployment)
11. [Design decisions and known limitations](#design-decisions-and-known-limitations)

---

## How to play

1. **Sign up or log in**, then click **New game**.
2. **Choose your nation.** Starting soldiers come from its real 2026 population (Worldometers), from 1 to 9. Nine rival nations are drawn at random, each led by an AI general. The turn order is random.
3. **Reinforce (from round 2).** You receive 2 soldiers per nation you hold. Tap your nations on the map, or use + and −, to place them in any combination.
4. **Attack (one per turn, optional).** Tap one of your nations with at least 2 soldiers, then an enemy nation. The button shows your chance to conquer.
5. **Roll.** Each side rolls one die per fighting soldier, up to the smaller side (the attacker always leaves one soldier at home). Die 1 fights die 1, die 2 fights die 2. The higher roll wins the pair; ties change nothing. Keep rolling, or **Retreat**, which ends your turn.
6. **Conquest.** When the defender reaches 0 soldiers you take the nation and gain `max(2, soldier value / 2)` soldiers. If your attacker drops to 1 soldier, the attack fails.
7. **Move troops** between your nations (at least 1 must stay behind) and **End turn**. The AI generals then play; use **Fast-forward** or **Skip to now** to speed them up.
8. **Win** by holding all 10 nations. **Lose** when your last nation falls. Either way, *The Sovereign Times* publishes an AI-written story of your war.

---

## Features

Beyond the core game:

- **AI generals with personalities**: Warlords attack on thin odds, Fortresses defend and only strike when victory is near certain, Schemers hunt weakened rivals. Each general speaks in character in the War room, and generals grow impatient in long wars so games always finish.
- **Real-time viewing of shared links**: SignalR pushes every move to every open screen with a live viewer count.
- **Graphics, animation, sound and haptics**: a hand-drawn world map, animated dice, sound effects, generated background music (an adventure theme on the map, a battle theme during attacks), and phone vibration.
- **Analytics**: a **Leaderboard** with four rankings computed by a MongoDB aggregation pipeline, a **player profile** page for every player, personal stats on My games, and platform statistics on the admin dashboard.
- **AI war report**: when a war ends, Gemini writes a newspaper story of the whole war from its event history.
- **Admin dashboard**: role-based access for administrators to view platform statistics, suspend or restore players, delete wars, and read an audit log.
- **Settings**: light, dark or device theme, music and volume, sound effects, haptics, replay speed and commentary. Saved to the player's account, so they follow them to any device.
- **Forgot password** with one-time emailed reset links.
- **Installable app**: add Sovereign 10 to a phone's home screen or a computer's apps; it opens full screen with its own icon.
- **Sharing**: share button and link previews (Open Graph tags) for social media.

---

## Technology

| Layer | Technology |
|---|---|
| Language / runtime | C# on .NET 9 |
| Front end | Blazor Web App (Interactive Server), from the .NET MAUI Blazor Hybrid and Web App template |
| Back end | ASP.NET Core (Razor components, minimal API endpoints, background services) |
| Real time | ASP.NET Core SignalR |
| Database | MongoDB Atlas (official MongoDB C# driver) |
| AI | Google Gemini API (REST) |
| Email | Gmail SMTP locally, Brevo API in production |
| Tests | xUnit (180 automated tests) |
| Hosting | Docker container on Render, continuous deployment from GitHub |

---

## Architecture

The solution is split into layers so that the rules of the game never depend on the database or the user interface.

| Project | Responsibility |
|---|---|
| `Sovereign10.Domain` | The game itself: `Game` aggregate, rules, dice, events, NPC strategy and personalities, battle odds, commentary and war report logic, leaderboard ranking, user and settings models. No database or web code. |
| `Sovereign10.Data` | MongoDB repositories, document mappings, indexes and the country seed data. |
| `Sovereign10.Shared` | Razor pages and components (war room, world map, dice, settings, admin, leaderboard), the client contracts (`IGameClient` and others), CSS and JavaScript. |
| `Sovereign10.Web` | The ASP.NET Core host: dependency injection, authentication, rate limiting, API endpoints, SignalR hub, the AI commentary worker, email, and security headers. |
| `Sovereign10.Tests` | xUnit tests for the domain. |
| `Sovereign10` | The .NET MAUI app shell from the template. Not used for the submission (see [Design decisions](#design-decisions-and-known-limitations)). |

Key patterns:
- **Domain model with an event log.** Every move produces events (`DiceRolled`, `CountryConquered`, `NpcDecisionMade` and so on). A game is stored as a **snapshot plus its event log**, which makes live replay, commentary, war reports and history possible.
- **Repository pattern and dependency injection.** The domain defines interfaces (`IGameRepository`, `IUserRepository`, `IBattleNarrator`, `IEmailSender`); the Data and Web projects implement them, so a provider can be swapped without touching the game logic.
- **Strategy pattern** for the NPCs (`INpcStrategy` / `CommanderStrategy` with `NpcProfile` personalities).
- **Optimistic concurrency and transactions.** Each save checks a `version` field and writes the game and its events in one MongoDB transaction; a per-game lock serialises requests.
- **Background processing.** AI commentary and war reports are written by a background worker, so the game never waits for the AI.

---

## Database design

MongoDB suits this game because a game is one nested document (players, territories, turn state) that is always read and written as a whole, while events are an append-only log.

| Collection | Contents | Indexes |
|---|---|---|
| `countries` | 234 countries: name, population, soldier value | `_id` = name |
| `users` | Username, email (lower case), BCrypt password hash, created date, suspended flag, **embedded `settings` document** | unique `email`, unique `usernameLower` |
| `games` | Summary fields for listing (owner, status, round, nations held…), `version`, and the **nested `state`** (players, territories, turn order, phase, active attack) | owner + updated, status + updated |
| `gameEvents` | Append-only event log, one document per event, with sequence number and event data | unique game + sequence |
| `commentary` | AI or template commentary lines per game, linked to the event they describe | game + sequence |
| `warReports` | The headline and story of each finished war | `_id` = game id |
| `passwordResets` | **Hashed** one-time reset tokens | TTL index (expire automatically), user + created |
| `adminAudit` | Who did what in the admin dashboard, and when | TTL index (180 days) |
| `dataProtectionKeys` | ASP.NET Core key ring, so logins survive server restarts | `_id` |

The leaderboard uses an **aggregation pipeline** (`$match` → `$sort` → `$group` with `$sum`, `$cond`, `$min`, `$max`) over the `games` collection.

---

## AI

1. **AI War Correspondent (live battle commentary).** `BattleReporter` turns raw events into facts (generals, soldiers, dice, losses, odds, result). Gemini writes one or two sentences of sports-style commentary from those facts only. Commentary appears under the map at the moment the replay reaches that battle, marked **AI**.
2. **AI war report.** When a war ends, `WarSummaryBuilder` reads the whole event history (rounds, eliminations, biggest upset, timeline) and Gemini writes a headline and a three-paragraph newspaper story.
3. **NPC decisions.** The generals use a deterministic strategy based on exact battle odds (`BattleOdds`), adjusted by personality. Every decision is explained in plain language in the War room.

Reliability and safety:
- The game never waits for the AI; commentary is generated in the background.
- If Gemini is unavailable, slow or out of quota, built-in templates are used, so commentary and reports always appear.
- A rate limit (12 calls per minute, 3 reserved for the player's own battles) protects the free quota.
- The prompts contain only game facts, and usernames are restricted to letters, numbers and `_`, which prevents prompt injection. Replies are cleaned (no markdown, emojis or links) and length-capped.
- Model names fall back automatically if Google retires one. Status: `/api/health/commentary`.

---

## Security

| Area | Measure |
|---|---|
| Passwords | BCrypt (work factor 12); strength rules enforced on the server |
| Login | Cookie authentication (HttpOnly, Secure, SameSite=Lax), antiforgery tokens, local-only return URLs |
| Brute force and flooding | Rate limits: 10 auth requests per minute per IP, 120 game actions per minute per user |
| Authorization | Only the logged-in owner can play a game; every move is re-validated on the server against all rules |
| Roles | Admin role from a configured email list; admin pages and API require the `Admin` policy; suspended players are rejected at login and within 5 minutes of an active session |
| Forgot password | 32-byte random tokens, only the SHA-256 hash stored, single use, 30-minute expiry, one email per 2 minutes, same response whether or not the email exists |
| Input validation | Server-side validation of all input; game ids must be 32 lowercase hex characters; search text is regex-escaped |
| Headers | `X-Content-Type-Options`, `X-Frame-Options`, `Referrer-Policy`, `Permissions-Policy` |
| Secrets | User Secrets locally and environment variables in production; never in source control |

More detail and a manual test checklist are in [`TESTING.md`](TESTING.md).

---

## Running it locally

### Prerequisites
- **Visual Studio 2022** (17.14 or later) with the **ASP.NET and web development** workload, or the **.NET 9 SDK**
- A **MongoDB** connection string (MongoDB Atlas free tier works)
- Optional: a **Google Gemini API key** (free from Google AI Studio). Without it, built-in commentary is used.
- Optional: a **Gmail address with an app password** for reset emails. Without it, reset links are printed in the console in Development.

### 1. Configure secrets
In Visual Studio, right-click **Sovereign10.Web** → **Manage User Secrets** and add:

```json
{
  "MongoDb": {
    "ConnectionString": "mongodb+srv://USER:PASSWORD@CLUSTER.mongodb.net/",
    "DatabaseName": "Sovereign10"
  },
  "Commentary": {
    "ApiKey": "YOUR-GEMINI-KEY"
  },
  "Email": {
    "Username": "you@gmail.com",
    "Password": "your-16-letter-app-password"
  },
  "Admin": {
    "Emails": [ "you@example.com" ]
  }
}
```

Or from a terminal in `Sovereign10/Sovereign10.Web`:

```
dotnet user-secrets set "MongoDb:ConnectionString" "mongodb+srv://..."
dotnet user-secrets set "MongoDb:DatabaseName" "Sovereign10"
```

If you use MongoDB Atlas, add your IP address under **Network Access**.

### 2. Run
- **Visual Studio:** set **Sovereign10.Web** as the startup project and press **▶ https**.
- **Command line:**
  ```
  dotnet run --project Sovereign10/Sovereign10.Web
  ```
Open the address shown (for example `https://localhost:7011`). On first start the 234 countries are seeded and all indexes are created automatically.

### 3. Check
- `/api/health/db` shows whether MongoDB is connected.
- `/api/health/commentary` shows whether the AI is enabled.

---

## Tests

180 automated xUnit tests cover the rules, combat (including a worked dice example), turns, elimination, persistence and replay, battle odds, NPC strategy and personalities, full simulated games, commentary, war reports, password resets, settings, admin rules and the leaderboard.

- **Visual Studio:** **Test → Run All Tests**
- **Command line:** `dotnet test Sovereign10.Tests`

The tests also run automatically in the Docker build, so a failing test stops a deployment.

---

## Deployment

- **Hosting:** Render web service (free plan, Frankfurt), built from the `Dockerfile` in the repository root.
- **Continuous deployment:** every push to `main` on GitHub triggers a build that **runs all tests** and then **publishes only the web project**. If a test fails, the live site keeps the previous version.
- **Configuration:** secrets are set as environment variables on Render (`MongoDb__ConnectionString`, `MongoDb__DatabaseName`, `Commentary__ApiKey`, `Email__Provider`, `Email__BrevoApiKey`, `Email__FromAddress`, `Email__PublicBaseUrl`, `Admin__Emails__0`, …).
- **Database:** MongoDB Atlas, hosted separately.
- **Email:** Render's free plan blocks SMTP ports, so production email is sent through the Brevo HTTP API (`IEmailSender` abstraction).
- **Logins across restarts:** the ASP.NET Core data protection key ring is stored in MongoDB, because Render's disk is wiped on restart.
- **Uptime:** an UptimeRobot monitor calls `/api/health/db` every 5 minutes, which keeps the free instance awake.

---

## Design decisions and known limitations

- **Website instead of the MAUI app.** The solution was created from the .NET MAUI Blazor Hybrid template, but the deployed product is the web application, which can also be installed on phones as a PWA. The MAUI project is left unchanged and is not part of the deployment.
- **No physical proximity.** Any nation can attack any other, which keeps wars fast.
- **Free hosting.** On Render's free plan the server can restart; games are never lost because everything is stored in MongoDB.
- **Reset emails** are sent from a free Gmail address, so they may land in the spam folder.
- **No strict Content Security Policy.** It risks breaking Blazor's scripts; the other security headers are in place.
- **Commentary** is written by AI where the free quota allows and by templates otherwise; each line shows whether it was AI-written.
