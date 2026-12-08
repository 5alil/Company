# Identity - Ubiquitous Language

Glossary of the terms used by the Identity bounded context, shared by domain experts and developers.

| Term | Meaning |
|---|---|
| User | A person who can sign in. Identified by a user id (`sub`) and a unique, lower-case, never-changing user name. |
| Local user | A user who signs in with a password kept by Identity (`Source = Local`). After SSO, only break-glass administrators. |
| External user | A user created just in time from the corporate SSO (`Source = External`), with no roles until an administrator grants them. |
| External login | The link (provider, subject) between an SSO identity and an internal user. |
| Local credential | The password hash of a local user, with its lockout counter and the must-change-password flag. |
| Password policy | Rules a new password must follow (length, character classes). Configured in `Identity:PasswordPolicy`. |
| Lockout | After too many consecutive wrong passwords the user cannot sign in until the lockout ends or an administrator unlocks them. |
| Must change password | Set for a new user and after an administrator reset: the password is temporary, and the next sign-in asks for a new one. |
| Disabled user | Keeps their data but cannot sign in or refresh; disabling ends every session. |
| Sign-in | Proving who you are (password now, SSO later). It opens nothing by itself; it lets the authorization endpoint open a session. |
| Session | One sign-in through the authorization endpoint for one client: an OpenIddict authorization. Its id is the `sid` claim. Revoking it ends its refresh token at once. |
| Access token | Our signed JWT, valid 15 minutes, sent by the SPA to the APIs through the gateway. |
| Refresh token | Opaque, one-time token (rotated on each use), kept by Web.Bff. Idle limit 8 hours; a session cannot be refreshed after 7 days. |
| Client | An application allowed to ask for tokens, e.g. `web-bff`. Not to be confused with the API services, which only validate tokens. |
| Security event | A fact for the audit trail (sign-in, failure, lockout, password change, session revoked), published on `identity.security-events.v1`. |
