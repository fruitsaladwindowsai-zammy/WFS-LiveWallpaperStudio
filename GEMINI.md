# Windows Native Rust Workspace Rules

1. **Docs Lookup (Context7):** Before writing or modifying code using the `windows` or `windows-sys` crates, query `context7` to verify the exact module path and required Cargo feature flags.
2. **Context Protection (Context Mode):** Route all `cargo check`, `cargo build`, and `cargo test` commands through context-mode tools or inspect diagnostics directly so raw compiler logs do not flood the context window.
3. **Verification:** Always verify that every new Win32/WinRT import has its corresponding feature enabled in `Cargo.toml` and passes `cargo clippy` cleanly before finishing a task.
