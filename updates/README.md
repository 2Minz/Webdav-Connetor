# UDrive update distribution

Pushes to `main` build a versioned Windows installer and publish it, the source archive,
checksums, and `latest.json` as assets of a GitHub release. Installed clients check the
latest release once per Windows boot and download only its installer after consent.
The metadata and installer are both served by this GitHub repository over HTTPS;
the metadata SHA-256 detects corruption but is not an independent publisher signature.
The workflow needs GitHub Actions permission to create releases. A `0.3.0` or newer
installation is needed before automatic checks are available.
