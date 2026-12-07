# ADR 0006 – Short-lived access tokens with rotating refresh tokens

**Status:** Accepted

## Context

The SPA originally received a two-hour JWT and nothing else. Long-lived bearer tokens cannot be revoked and are
valuable if stolen (the app stores the session in `localStorage`); very short tokens without refresh make users
sign in constantly.

## Decision

- Access tokens (JWT, HMAC-SHA256) live `Jwt:AccessTokenMinutes` (15). Token lifetime is validated against the
  injected `TimeProvider`, so tests can move time.
- Login/registration also issue an opaque refresh token (32 random bytes, base64url) valid `Jwt:RefreshTokenDays`
  (7). Only its **SHA-256 hash** is stored; tokens issued from one sign-in share a `FamilyId`.
- `POST /api/v1/auth/refresh` **rotates**: the presented token is claimed with a conditional
  `UPDATE ... WHERE RevokedAtUtc IS NULL` (exactly one concurrent caller wins) and a new token in the same family
  is issued in the same transaction.
- **Reuse detection**: presenting an already-rotated token revokes the whole family (`ReuseDetected`), writes an
  `Auth.RefreshTokenReuseDetected` audit entry and returns 401. Either the attacker or the user used it first; both
  must sign in again. Deactivated doctors' families are revoked on refresh.
- `POST /api/v1/auth/logout` revokes the family and is silent for unknown tokens.
- Auth endpoints are rate limited per client IP (`RateLimiting:AuthPermitLimit` per `AuthWindowSeconds`).
- In Angular, the interceptor refreshes once on a 401 and replays the request. Concurrent 401s share one
  in-flight refresh (`shareReplay`), because a second refresh with the same token would look like theft.

## Consequences

- A stolen access token is useful for at most 15 minutes; a stolen refresh token is detected on its next use by
  the legitimate client.
- One extra table and a write per refresh.
- Tokens remain readable by JavaScript (XSS risk). The CSP served by nginx and Angular's template sanitisation
  reduce that risk; an httpOnly-cookie/BFF setup would remove it (listed as next step).

## Alternatives considered

- **httpOnly SameSite cookies (BFF)** – strongest against XSS token theft, but needs CSRF protection and a
  same-site deployment; planned as a production step.
- **Reference tokens / introspection** – revocable, but every request hits the token store.
- **Sliding refresh without rotation** – simpler, but cannot detect replay.
