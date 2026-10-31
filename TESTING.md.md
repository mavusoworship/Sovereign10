# Sovereign 10 – Testing & Security

## 1. Automated tests (xUnit, `Sovereign10.Tests`)

Run in Visual Studio with **Test → Run All Tests**, or `dotnet test` from the solution folder.

| Area | What is covered |
|---|---|
| Rules | Population → soldier table, dice count, conquest bonus, reinforcements (2 per country from round 2) |
| Combat | Brief example (10 vs 2), ties, conquest, failed attacks, one attack per turn, stopping an attack |
| Turns | Turn order, skipping eliminated players, reinforcement phase, transfers, win and loss conditions |
| Game creation | 10 countries, 1 human + 9 AI generals, random opponents, unknown country rejected |
| Persistence | Snapshot + event log round trip, restoring an attack in progress, JSON round trip of every event |
| AI generals | Battle odds formula (checked against simulation), strategy decisions, full simulated games with only legal moves |
| Personalities | Warlord / Fortress / Schemer behave differently on the same board, in-character quotes, war fatigue |
| Commentary | Battle reports from real events, templates, prompt contents, AI reply cleaning, rate limiting |
| Edge cases | Actions after game over, bad reinforcements and transfers, attacks on countries outside the game, game id validation |

## 2. Manual test checklist

| # | Steps | Expected result |
|---|---|---|
| 1 | Sign up with username `ab` | Rejected: 3–20 letters, numbers or _ |
| 2 | Sign up with password `password` | Rejected: needs a letter and a number |
| 3 | Sign up twice with the same email | Second attempt rejected |
| 4 | Log in with a wrong password 11 times in a minute | Wrong password message, then HTTP 429 (rate limited) |
| 5 | Open `/new-game` while logged out | Prompted to log in |
| 6 | Search nations for `af`, filter Large · 7–9, sort by Population | List narrows and re-orders correctly |
| 7 | Start a war | Opening AI turns replay on the map; then "YOUR TURN!" |
| 8 | Place reinforcements that don't add up | Place button disabled |
| 9 | Attack, roll until conquered | Dice animate, soldiers update, country changes colour, bonus soldiers added |
| 10 | Open the game link in a private window (not logged in) | Spectator view, live updates, viewer count goes up, no action buttons |
| 11 | Open the same game in two tabs and play in one | Other tab replays the moves live |
| 12 | My wars: filter Won / Lost, search by nation, delete with confirmation | Correct list, delete needs two clicks |
| 13 | Visit `/does-not-exist` | Friendly "Lost in the fog of war" page |
| 14 | Visit `/games/abc` | "That game does not exist" message |
| 15 | `/api/health/db` and `/api/health/commentary` | MongoDB connected; AI enabled with line counts |
| 16 | Remove the Gemini key and play | Commentary still appears (built-in lines), game never waits |

## 3. Security measures

| Threat | Protection |
|---|---|
| Password theft | BCrypt hashing (work factor 12); passwords never stored or logged |
| Password guessing | Login/sign-up limited to 10 attempts per minute per IP |
| Request flooding | Game actions limited to 120 per minute per user; SignalR viewers limited to 5 games per connection |
| Cheating / acting for others | Every move is checked on the server: logged-in owner only, current player only, all game rules re-validated |
| Double clicks / two tabs | Per-game lock plus optimistic concurrency (`version` field) in MongoDB |
| Cross-site request forgery | Antiforgery tokens on forms; cookies are HttpOnly, Secure, SameSite=Lax |
| Open redirects | Return URLs must be local |
| NoSQL injection | Typed MongoDB driver filters only; search text is regex-escaped; game ids must be 32 lowercase hex characters |
| Cross-site scripting | Blazor HTML-encodes all output; usernames limited to letters, numbers and _ |
| Clickjacking / sniffing | `X-Frame-Options: DENY`, `X-Content-Type-Options: nosniff`, `Referrer-Policy`, `Permissions-Policy` |
| AI prompt injection | Only game facts are sent to the AI; names come from our own data or restricted usernames; replies are cleaned and length-capped |
| Leaked secrets | Connection string and API key live in User Secrets locally and in Azure App Settings in production, never in Git |
| Errors leaking details | Friendly error pages in production; API errors return problem details without stack traces |
