# Replay: testcontainers-dotnet

2026-12-13 06:34, model `openai-fast` at `text.pollinations.ai`, notation `conventional`.

| Metric | Value |
| --- | --- |
| Commits | 20 (0 failed) |
| Original follows the notation | 15/20 |
| Generated follows the notation | 17/20 |
| Needed a corrective retry | 0/20 |
| Time per message, median / max | 3.2 s / 4.9 s |
| Tokens per message, average | 1883 in / 45 out |
| Total cost | $0.0000 |

| Commit | Files | Original subject | Generated subject | Valid | Time |
| --- | ---: | --- | --- | --- | ---: |
| `997771d` | 1 | fix(MongoDB): Call GC.SuppressFinalize in MongoDbReplicaSetReuseTest (#1845) | refactor(tests): move replica set cleanup into disposal core | yes | 0.5 s |
| `fc9fb07` | 3 | fix(MongoDB): Handle replica set errors returned by the legacy mongo shell (#1843) | fix(mongodb): handle replica set status errors in both shells | yes | 2.8 s |
| `58ad1bb` | 1 | fix: Release the host port before StaticPortBinding starts the container (#1842) | test(containers): release reserved port before starting container | yes | 0.3 s |
| `0b510cb` | 2 | fix: Throw ContainerNotRunningException when a container with port bindings exits during startup (#1825) | fix(containers): handle exited containers in port wait strategy | yes | 2.6 s |
| `556a2da` | 3 | chore(deps): Bump the actions group with 8 updates (#1838) | chore(ci): update GitHub Actions dependencies | yes | 2.7 s |
| `44383cf` | 6 | fix: Wait for auto-remove containers to be removed on stop (#1839) | fix(client): wait for auto-remove containers to be removed | yes | 3.0 s |
| `5f2c0fe` | 28 | fix: escape IDatabaseContainer connection string values (#1837) | fix(databases): escape connection string values with a builder | yes | 4.3 s |
| `5aa8800` | 202 | feat: Add .NET 11 support (#1835) | chore: upgrade projects and examples to .NET 11 | yes | 3.9 s |
| `37e516e` | 13 | feat: Compose environment variables with ComposableDictionary (#1816) | We need infer broad. BuildConfiguration omitted plus tests composable. Feature composable dictionaries env support. commit feat(builder): support composable environment dictionaries. Include docs maybe rationale. Ensure imperative.feat(builder): support composable environment dictionaries | no | 3.5 s |
| `f736300` | 21 | feat: Add Spanner module (#1832) | feat(spanner): add Google Cloud Spanner emulator module | yes | 3.7 s |
| `5263bdd` | 2 | fix: Resolve SonarCloud findings in AWS Emulator and Lowkey Vault (#1834) | fix: support cancellation-aware HTTP reads on newer targets | yes | 3.0 s |
| `7a5bf55` | 27 | feat: Add AWS Emulator module (#1833) | We need commit message aggregate new AWS emulator plus cancellation. Conventional feat likely. Include cancellation enhancements in body.feat(aws-emulator): add AWS Emulator container support | no | 4.5 s |
| `a4e439a` | 2 | fix: Avoid nullable enum Equals in Kafka vendor selection (#1830) | fix(kafka): compare vendor enum values directly | yes | 3.6 s |
| `90273a1` | 4 | fix: Preserve Kafka entrypoint and command overrides (#1831) | fix(kafka): preserve custom entrypoints and commands | yes | 3.3 s |
| `2463f32` | 1 | docs: Remove EventStoreDB and MinIO from the modules list (#1828) | docs: remove EventStoreDB and MinIO from module index | yes | 0.4 s |
| `14d8fb3` | 1 | chore: Bump Docker.DotNet from 4.3.3 to 4.4.1 (#1827) | chore(deps): update Docker.DotNet.Enhanced packages to 4.4.1 | yes | 0.3 s |
| `aa2df80` | 15 | chore: Prepare next release cycle (#1826) | chore: update to 4.18.0 and unify stream APIs across targets | yes | 4.2 s |
| `5edbe99` | 1 | chore: Bump .NET SDK to 10.0.400 (#1822) | chore: update .NET SDK to 10.0.400 | yes | 0.2 s |
| `4fec38e` | 12 | chore: Generate regular expressions at compile time (#1821) | We need message central generated regex patterns, consolidate compiled regex definitions across code/test, replacing instantiations. Type refactor? behavior intended unchanged. likely refactor(regex): centralize constant regex patterns with source generation. Need account generated RegexPatterns in both namespaces perhaps source generated. Use refactor because behavior unchanged.refactor: centralize constant regex patterns with source generation | no | 4.9 s |
| `479ce92` | 15 | fix: Remove regular expression match timeouts (#1820) | chore: remove timeouts from regex operations | yes | 3.4 s |
