# Security Policy

## Supported versions

Please check whether the issue also affects the latest release before reporting
it, when possible. A support policy for older versions has not been defined.

## Reporting a vulnerability

Please report suspected vulnerabilities privately through [GitHub's security
advisory reporting](https://github.com/elhosayny/AutoSpan/security/advisories/new).
Do not disclose sensitive details in a public issue or pull request before the
maintainers have had an opportunity to investigate.

Include the affected AutoSpan version, a description of the impact, and steps
or a minimal example to reproduce the issue. Remove credentials and other
unnecessary sensitive data from the report. Maintainers can follow up privately
if more information is needed.

For tracing-related reports, include the relevant instrumentation and exporter
configuration without sharing sensitive telemetry. AutoSpan exports arguments
only when explicitly annotated with `[SpanTag]` and does not export exception
messages; report any violation of these guarantees privately.
