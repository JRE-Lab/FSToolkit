# Contributing to FSToolkit.Next

Even though this is primarily a single-author project, the workflow below keeps the codebase
consistent and the audit/test discipline intact.

## Project layout

- `src/FSToolkit.Core` - all logic, no UI. Anything testable lives here.
- `src/FSToolkit.App` - WPF UI only (MVVM). No business logic.
- `scripts/<category>/` - the PowerShell action scripts, copied next to the exe at build time.

## Adding a new action

An action is two things: a C# class that declares it, and a `.ps1` that does the work.

1. **Write the script** under `scripts/<category>/your-action.ps1`.
   - It must be **loopback-safe** - running against `.` / `localhost` must behave like a remote run.
   - Emit objects (not formatted text) so the result table populates correctly.
   - Keep destructive/active-network behaviour explicit and documented at the top of the file.

2. **Declare the action** with a `ScriptAction` subclass in the matching
   `FSToolkit.Core/...Actions.Implementations.<Category>` folder:

   ```csharp
   public sealed class YourAction : ScriptAction
   {
       public override string Id => "category.your-action";
       public override string DisplayName => "Human-readable name";
       public override string Description => "One sentence on what it does. Note if it is audited/active.";
       protected override string ScriptRelativePath => "category/your-action.ps1";
       // declare Parameters if the script takes any; mark secrets ActionParameterKind.Password
   }
   ```

3. **Mark secrets** as `ActionParameterKind.Password` so they are redacted in the audit log.

4. **Document it** - add a line to [`SCRIPT-REFERENCE.md`](SCRIPT-REFERENCE.md) and bump
   [`CHANGELOG.md`](CHANGELOG.md).

## Testing

- **PowerShell scripts** - `scripts/tests/Script.Smoke.Tests.ps1` parse-checks every `.ps1`.
  Run with Pester:
  ```powershell
  Invoke-Pester scripts/tests
  ```
- **Audit integrity** - `scripts/tests/verify_hash_chain.py` checks the hash-chain design in Python.
  It does not read a real `audit.db`.
- **Build must be clean** - `dotnet build FSToolkit.Next.sln -c Release` with 0 errors. The nullable-reference warnings are known.

## Verify before you ship

This tool runs against live machines, so the bar is "I saw it work," not "it should work":

- Build clean, run the smoke tests, and exercise the new action against `.` (local) **and** a
  real remote target before committing.
- Don't claim a fix works until you've observed the corrected behaviour.

## Commits & versioning

- One logical change per commit; reference the action `Id` or area in the message.
- Tag releases to match the app `Version` (e.g. `git tag v10.6.5`) so each USB build maps to an
  exact commit.
