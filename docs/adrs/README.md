# ADRs — `processamento-service`

Decisões de implementação deste bounded context. ADRs transversais: [`fiap-x-vcosta/docs`](https://github.com/fiap-x-vcosta/docs/tree/main/adrs).

| ADR | Tema | Status |
|-----|------|--------|
| [001](001-checkpoint-retomada.md) | Split api/worker + checkpoint/retomada | Aceito |
| [002](002-keda-scale-fila-postgres.md) | KEDA por fila Postgres (scale-to-zero; handoff na API) | Aceito |
