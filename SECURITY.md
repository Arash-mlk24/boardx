# Security Policy

## Reporting a vulnerability

**Please don't report security problems in public issues.**

Use GitHub's private reporting instead: open the repository's **Security** tab and choose
**Report a vulnerability** ([direct link](../../security/advisories/new)). Only the maintainers can see the report.

Please include:
- what the problem is and what an attacker could do with it,
- steps to reproduce (and a proof of concept if you have one),
- the BoardX version or commit you tested.

You'll get a reply within 7 days. Once the problem is confirmed, we'll work on a fix and publish a release
with a security advisory that credits you, unless you'd rather stay anonymous.

## Supported versions

Only the latest release gets security fixes.

## Hardening tips for self-hosters

- Serve BoardX over HTTPS behind a reverse proxy; don't expose port 8080 to the internet directly.
- Use a strong `BOARDX_ADMIN_PASSWORD`, and remove `BOARDX_ADMIN_RESET` once you've used it.
- Back up the `/app/data` volume, and keep it private: it contains the database and the encryption keys.
- Leave `BOARDX_ALLOW_INSECURE_TLS` off unless you understand why you need it.
