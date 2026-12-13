# Replay: testcontainers-dotnet

2026-12-13 05:56, model `openai-fast` at `text.pollinations.ai`, notation `conventional`.

| Metric | Value |
| --- | --- |
| Commits | 20 (4 failed) |
| Original follows the notation | 15/20 |
| Generated follows the notation | 16/16 |
| Needed a corrective retry | 0/16 |
| Time per message, median / max | 4.1 s / 5.3 s |
| Tokens per message, average | 1642 in / 39 out |
| Total cost | $0.0000 |

| Commit | Files | Original subject | Generated subject | Valid | Time |
| --- | ---: | --- | --- | --- | ---: |
| `997771d` | 1 | fix(MongoDB): Call GC.SuppressFinalize in MongoDbReplicaSetReuseTest (#1845) | refactor(tests): move replica set cleanup into disposal core | yes | 3.2 s |
| `fc9fb07` | 3 | fix(MongoDB): Handle replica set errors returned by the legacy mongo shell (#1843) | fix(mongodb): handle replica set errors from both shell versions | yes | 3.9 s |
| `58ad1bb` | 1 | fix: Release the host port before StaticPortBinding starts the container (#1842) | test(containers): release reserved port before starting container | yes | 3.8 s |
| `0b510cb` | 2 | fix: Throw ContainerNotRunningException when a container with port bindings exits during startup (#1825) | fix(containers): handle port wait strategies for exited containers | yes | 3.8 s |
| `556a2da` | 3 | chore(deps): Bump the actions group with 8 updates (#1838) | chore(ci): update GitHub Actions dependencies | yes | 4.0 s |
| `44383cf` | 6 | fix: Wait for auto-remove containers to be removed on stop (#1839) | fix(containers): wait for auto-remove containers to be removed | yes | 4.2 s |
| `5f2c0fe` | 28 | fix: escape IDatabaseContainer connection string values (#1837) | error: text.pollinations.ai returned 413: HTTP 413 (: PAYLOAD_TOO_LARGE) Prompt too long for the free Classic API: 16,000 characters max (about 4,000 tokens), counting messages and tools. Shorten it, or use long prompts and every model with a Pollinations API key at https://enter.pollinations.ai/?ref=text | no | 1.5 s |
| `5aa8800` | 202 | feat: Add .NET 11 support (#1835) | error: text.pollinations.ai returned 413: HTTP 413 (: PAYLOAD_TOO_LARGE) Prompt too long for the free Classic API: 16,000 characters max (about 4,000 tokens), counting messages and tools. Shorten it, or use long prompts and every model with a Pollinations API key at https://enter.pollinations.ai/?ref=text | no | 2.2 s |
| `37e516e` | 13 | feat: Compose environment variables with ComposableDictionary (#1816) | feat(builders): support composable environment dictionaries | yes | 4.3 s |
| `f736300` | 21 | feat: Add Spanner module (#1832) | error: text.pollinations.ai returned 413: HTTP 413 (: PAYLOAD_TOO_LARGE) Prompt too long for the free Classic API: 16,000 characters max (about 4,000 tokens), counting messages and tools. Shorten it, or use long prompts and every model with a Pollinations API key at https://enter.pollinations.ai/?ref=text | no | 1.3 s |
| `5263bdd` | 2 | fix: Resolve SonarCloud findings in AWS Emulator and Lowkey Vault (#1834) | fix: improve AWS profile parsing and honor cancellation tokens | yes | 5.2 s |
| `7a5bf55` | 27 | feat: Add AWS Emulator module (#1833) | error: text.pollinations.ai returned 413: HTTP 413 (: PAYLOAD_TOO_LARGE) Prompt too long for the free Classic API: 16,000 characters max (about 4,000 tokens), counting messages and tools. Shorten it, or use long prompts and every model with a Pollinations API key at https://enter.pollinations.ai/?ref=text | no | 1.5 s |
| `a4e439a` | 2 | fix: Avoid nullable enum Equals in Kafka vendor selection (#1830) | fix(kafka): resolve vendors with explicit configuration | yes | 4.0 s |
| `90273a1` | 4 | fix: Preserve Kafka entrypoint and command overrides (#1831) | fix(kafka): preserve custom entrypoint and command | yes | 4.7 s |
| `2463f32` | 1 | docs: Remove EventStoreDB and MinIO from the modules list (#1828) | docs: remove EventStoreDB and MinIO from module index | yes | 3.3 s |
| `14d8fb3` | 1 | chore: Bump Docker.DotNet from 4.3.3 to 4.4.1 (#1827) | chore(deps): update Docker.DotNet.Enhanced packages to 4.4.1 | yes | 4.1 s |
| `aa2df80` | 15 | chore: Prepare next release cycle (#1826) | fix: restore cross-target stream API compatibility | yes | 4.3 s |
| `5edbe99` | 1 | chore: Bump .NET SDK to 10.0.400 (#1822) | chore: update .NET SDK to 10.0.400 | yes | 3.0 s |
| `4fec38e` | 12 | chore: Generate regular expressions at compile time (#1821) | refactor: centralize constant regex patterns with generated regexes | yes | 5.3 s |
| `479ce92` | 15 | fix: Remove regular expression match timeouts (#1820) | chore: remove regex timeouts and suppress S6444 analyzer warning | yes | 4.5 s |
