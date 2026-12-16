@E2E-TEST-CODE-RULES.md

## Gotchas

- The TestApplication runs in a container from its build output, which the build copies into `bin/<configuration>/net11.0/TestApplication/`: with `--no-build`, changes to the library or the app aren't tested until you build.
- Name Docker Hub images in `Infrastructure/Containers/Components.cs` without a registry and with a pinned tag, so `TESTCONTAINERS_HUB_IMAGE_NAME_PREFIX` can redirect them.
