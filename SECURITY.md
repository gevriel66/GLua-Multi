# Security Policy

## Reporting a vulnerability

Please **do not** open a public issue for security vulnerabilities. Use GitHub's private
vulnerability reporting: **Security → Report a vulnerability** on this repository
(https://github.com/gevriel66/GLua-Multi/security/advisories/new).

Never include any of the following in an issue, discussion or report message:

- `.ROBLOSECURITY` cookies or exported vault passwords
- `accounts.json` or `settings.json` contents
- private server links or invite codes
- proxy credentials, Discord webhook URLs or Telegram bot tokens
- screenshots showing account cookies, private server links or personal account data

When reporting, include only:

- GLua Multi version (shown in the app subtitle or **Tools → Copy diagnostics**)
- Windows version and architecture
- Steps to reproduce, expected vs actual behavior
- Impact assessment and any suggested fix

You should receive an initial response within a few days. Please give us a reasonable window to
fix the issue before any public disclosure.

## Scope

In scope:

- local secret storage (DPAPI-protected cookies, proxies, webhook URLs and bot tokens)
- encrypted vault export/import
- notification and proxy handling
- release artifacts, build scripts and update/integrity checks

Out of scope:

- Roblox account bans or Terms of Service enforcement
- vulnerabilities in the Roblox client or Roblox services
- third-party custom launcher executables configured by the user
- social engineering or issues requiring a compromised local machine

## Safe testing

Use a throwaway Roblox account and synthetic test data. Do not test against accounts or
environments you do not own or have permission to test.
