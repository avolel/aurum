# Auth: passwords and sign-in sessions (D-31)

`PasswordService` hashes and checks passwords with ASP.NET's `PasswordHasher` (PBKDF2, a deliberately
slow, salted hash). `RedisSessionStore` keeps sign-in sessions in Redis. The commands that use them are
in `Aurum.App.Application/Sessions/` and `Users/`; the request side is `Aurum.Api/Auth/`. References
Data (for the `User` type) and SharedKernel only. Both classes are `internal`; `Program.cs` and the
tests reach them through `InternalsVisibleTo`.

```
Sign in   POST /api/v1/sessions → SignInCommandHandler → RedisSessionStore.CreateAsync → token (once)
Request   Authorization: Bearer <token> → SessionAuthenticationHandler → GetAndSlideAsync → claims
Sign out  DELETE /api/v1/sessions/current → RevokeAsync(userId, sid)
```

## Rules that are easy to break

- **A session exists only for an Active user.** Lock, deactivate, an Admin setting a password and
  the auto-lock call `RevokeAllAsync`; changing your own password calls `RevokeOthersAsync`. The
  per-request check is one Redis read and never asks Postgres, so this rule is the only thing that
  makes a lock take effect.
- **A command that ends sessions loads its user `FOR UPDATE` first** (`GetByIdForUpdateAsync` /
  `GetByUserNameForUpdateAsync`). `TransactionBehavior` saves the change only after the handler
  returns, so "change the user, then revoke" leaves a gap a sign-in can slip a session into. The row
  lock closes it: a sign-in under way finishes first (and its session is ended), or waits and then
  sees the new state. Details in `Infrastructure.Data/CLAUDE.md`.
- **Register and set-status take `LockUserAdministrationAsync` (a Postgres advisory lock) before any
  row, always in that order.** It stops two registers on an empty table both becoming Admin, and two
  Admins each locking or deactivating the other until none is left.
- **The raw token exists in two places only**: the sign-in reply body and
  `SessionAuthenticationHandler`. Redis keys, the `sid` claim and everything logged hold its SHA-256
  hash (lowercase hex). A Redis dump yields no usable token, and a key name in a Redis error message
  can't leak one.
- **The per-user set `aurum:user-sessions:{id}` has no expiry.** If it expired while a session in it
  was alive, `RevokeAllAsync` would miss that session. Entries for expired sessions are removed at the
  next sign-in instead (`PruneExpiredAsync`).
- **`RevokeAllAsync` removes only the hashes it read**, not the whole set, so a session created during
  the call keeps its entry and a later revoke still finds it.
- **`GetAndSlideAsync` uses `GETEX`**: one command reads the session and restarts its 8-hour idle
  timer, so it can't expire between the two.
- **Sign-in never says why it refused.** Unknown name, wrong password, locked and deactivated all
  return null (one 401, one message). An unknown name still costs a hash, and the password is checked
  before the status, so the reply time doesn't say which it was.
- **A refusal is a result, not an exception**, in every session and user command. An exception would
  roll back the transaction and lose the failure count.
- **Commands and request records that hold a password override `ToString()`.** A C# record prints
  every property; `TokenNeverLoggedTests` fails if an override goes and something logs the request.
  Validators use fixed messages, never `{PropertyValue}`.
- StackExchange.Redis takes no `CancellationToken`; the store checks `ct` before starting, and the
  client's own timeout bounds each call.

## Lock rules

| Case | Result |
|---|---|
| 5 wrong passwords in a row, normal user | Locked with no end time; an Admin unlocks (`PUT /users/{id}/status` Active) |
| 5 wrong passwords in a row, Admin | Locked until `LockedUntil` (15 min); the next sign-in after that lifts it |
| Manual lock (status endpoint) | No end time, Admin or not; clears an automatic lock's end time |
| Wrong password while locked | Not counted |
| Deactivated | Final: any status change is refused |

**Known gap: the auto-lock can leave no active Admin.** `SignInCommandHandler` doesn't take the
advisory lock or check the Admin count; only the status endpoint does. An only Admin who is
auto-locked is back after 15 minutes; a normal user can't do the same.

## Not handled

Rate limiting by IP address (anyone can lock an account, and sign its owner out, with five wrong
passwords), refresh tokens, multi-factor sign-in, email and password reset, tenants. Wrong current
passwords on change-password aren't counted. A WebSocket already open stays open after its session
ends. If Redis is down, every request carrying a token gets a 500.
