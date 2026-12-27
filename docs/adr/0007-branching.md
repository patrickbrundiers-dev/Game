# 0007: Branch-Modell

Status: Vorgegeben vom Auftraggeber, 27.12.2026

```
main
  ├── develop
  │     ├── feature/world-map
  │     ├── feature/simulation-core
  │     ├── feature/military-system
  │     └── feature/economy
  └── release/v0.1.0
```

- Feature-Branches starten von `develop`, ihre Pull Requests gehen nach `develop`.
- Release-Branches führen nach `main`.
- Niemand committet direkt auf `main`. Einzige Ausnahme war der leere Anfangscommit: Ohne ihn gab es keinen Branch,
  gegen den ein Pull Request möglich gewesen wäre.
- Feature- und Release-Branches entstehen erst, wenn an ihnen gearbeitet wird.
- Der M0-Branch heißt aus technischen Gründen `claude/project-thread-qsvokg`.
