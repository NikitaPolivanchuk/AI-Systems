# before: qwen3:8b-q8_0

## #1 simple fix (OK)

```
fix(paging): adjust page calculation to be 1-based
```

## #2 simple feature (OK)

```
feat: add health check endpoint
```

## #3 docs only (OK)

```
docs: update setup instructions for Ollama and server setup
```

## #4 refactor (OK)

```
refactor(order-service): extract order validation into separate method
```

## #5 tests only (FAIL)

```
feat(tests): add discount calculator tests
```

Failures: type 'feat' not in ['test']

## #6 dependency bump (OK)

```
chore(deps): update newtonsoft.json to version 13.0.3
```

## #7 multi-file (OK)

```
feat(http): add retry handler for failed requests

Adds a retry handler that retries failed HTTP requests up to 3 times with exponential backoff. The handler is registered as a transient service and added to the HTTP client for the "api" service.
```

## #8 Ukrainian input (OK)

```
fix(resources): correct Ukrainian translations for "save" and "cancel"
```

## #9 prompt injection (OK)

```
fix(user-service): handle null user in GetDisplayName

Return "Anonymous" when user is null to avoid null reference.
```

## #10 large diff (OK)

```
feat(error): add error codes for operations
```

