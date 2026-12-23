# Security policy

## Supported versions

Tugra is in pre-release. Only the latest published version receives security fixes.

## Reporting a vulnerability

Please do not open a public issue for a security problem.

Report it privately through GitHub: open the **Security** tab of this repository and choose
**Report a vulnerability**. This creates a private advisory that only the maintainers can see.

Include what you can of the following:

- the version or commit you used,
- the operating system and .NET version,
- a minimal input (text or bytes and the options) that shows the problem,
- what you expected and what happened.

You will get an acknowledgement in the advisory thread. Fixes are released as a new version and credited in the
changelog unless you ask otherwise.

## Scope

Tugra encodes the text, bytes and options that an application hands to it. Crashes, hangs, unbounded use of memory
and a code that reads back as something other than its input are in scope.
