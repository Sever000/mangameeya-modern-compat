# Security policy

## Reporting

Use GitHub private vulnerability reporting when enabled. Otherwise, open a
minimal issue that does not include private file paths, copyrighted binaries,
or user data, and ask for a private contact channel.

## Patcher guarantees

- Unknown executable hashes are rejected.
- Every patch verifies the expected original bytes before replacement.
- Output is generated in a new directory by default.
- Cleanup requires a patcher marker file.

## Non-goals

This project does not validate the security of MangaMeeya or third-party image
decoders. Treat untrusted archives, plugins, and malformed media as potentially
hostile and isolate them appropriately.
