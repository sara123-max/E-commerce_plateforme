# Staff invitations and team management (US-010–012, D52–D53)

## Lifecycle of an invitation

1. **Invite** — `POST /api/v1/store/team/invitations` `{ contact, role }` (Owner, or Administrator for the roles below Administrator).
   Checks: valid email or phone, not already in the team, no pending invitation for the same contact, a free seat.
   Creates the row (`Pending`, 7 days), stores only the SHA-256 of a 32-byte random token, sends the link
   `<frontend>/invitation#token=…` by email or SMS. If the send fails, the transaction is rolled back (503).
2. **Resend** — `POST …/invitations/{id}/resend`: new token (the old link stops working), 7 more days, 1 minute between
   sends, 5 sends max. An invitation past its 7 days takes a seat again, so the limit is re-checked.
3. **Revoke** — `DELETE …/invitations/{id}`: status `Revoked`, the link stops working, the seat is freed.
4. **Expire** — after 7 days the link no longer works and the seat is free. The row stays `Pending` until a new
   invitation for the same contact closes it as `Expired` (the team page shows it as expired).
5. **Accept** — `POST /api/v1/auth/invitations/lookup` `{ token }` shows the shop, role, masked contact and whether an
   account exists; `POST /api/v1/auth/invitations/accept` `{ token, fullName?, password }`:
   existing staff account → its password (lockout applies); otherwise a new account (contact verified by the link).
   Under the shop's `Limits` lock: invitation still open, seat check (members only), membership `Active` with the
   invited role, invitation `Accepted` (single use). Returns a session for THAT shop.

## Team

- `GET /api/v1/store/team` — seats (used / max / available), members (with `canManage`), pending invitations.
- `POST /api/v1/store/members/{userId}/disable` | `/enable`, `DELETE /api/v1/store/members/{userId}` — Owner protected,
  nobody acts on themselves, Administrator limited. Effect is immediate (the tenant resolution checks the membership on
  every request). Removing deletes the membership only, never the account.
- `POST /api/v1/auth/switch-store` `{ storeId }` — access token + refresh cookie; active membership required.

## Seats (D53)

used = Owner + active members (+ legacy `Invited`) + pending invitations not expired. Checked on invite, resend of an
expired invitation and re-enable. On accept only members are counted. A downgrade removes nobody.
