#TSQR Tool Library

tech refined <--EOF

## Run the e2e tests

The e2e tests are in `tests/TSQR.ToolLibrary.E2E`. They call the Tool Library through the gateway.

1. Start the stack with `tsqr-deploy/e2e/stack-up.sh`. Export the `BISHOP_ENV` lines that it prints.
2. Run `dotnet test tests/TSQR.ToolLibrary.E2E --filter Category=e2e`.
3. Stop the stack with `tsqr-deploy/e2e/stack-down.sh`.

The unit test run uses `--filter "Category!=e2e"` and does not run these scenarios.
