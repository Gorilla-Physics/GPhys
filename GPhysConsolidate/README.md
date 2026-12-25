# GPhysConsolidate

From the repository root, preview and validate changes:

```powershell
.\GPhysConsolidate\Run.ps1
```

Apply the changes:

```powershell
.\GPhysConsolidate\Run.ps1 -Apply
```

Combine whole files listed in `groups.json` (comments removed, partial classes merged) without touching anything else:

```powershell
.\GPhysConsolidate\Run.ps1 -GroupsOnly -Apply
```

Each group names an `output` file and its `sources`; sources already merged into the output are skipped on later runs.
