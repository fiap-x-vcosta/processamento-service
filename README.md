# processamento-service

Bounded context de processamento de mídia do sistema FIAP X: `processamento-api` + `processamento-worker`. Org [`fiap-x-vcosta`](https://github.com/fiap-x-vcosta).

Canon de produto: [`docs`](https://github.com/fiap-x-vcosta/docs).

## Escopo

- Split api/worker ([ADR 004](https://github.com/fiap-x-vcosta/docs/blob/main/adrs/004-processamento-checkpoint-retomada.md))
- Progresso canônico no Postgres ([ADR 002](https://github.com/fiap-x-vcosta/docs/blob/main/adrs/002-progresso-cache-bff.md))
- Bucket próprio frio `fiap-x-processamento-frames` (frames + zip) — [ADR 001](https://github.com/fiap-x-vcosta/docs/blob/main/adrs/001-storage-multi-tier.md)
- Outbox/inbox ([ADR 003](https://github.com/fiap-x-vcosta/docs/blob/main/adrs/003-outbox-inbox.md))
- Amostragem RF22: `FramesPorAmostra = 30` (`0`, `30`, `60`, …); `TotalFrames` vem do upload (sem ffprobe neste serviço)
- Checkpoint: `Checkpoint__EveryNFrames` (default `10` amostras entre commits)
- **Sem** thumbs de catálogo e **sem** GET frame — thumbs só em `upload`
- **Sem smoke próprio** — smoke via e2e
- **Sem HTTPRoute público** — acesso via `bff` / chamadas internas

## Layout

| Peça | Papel |
|------|--------|
| `src/Domain` | `Processamento`, lease/checkpoint, outbox/inbox, amostragem |
| `src/Application` | UseCases MediatR + options (`CheckpointOptions`) |
| `src/Infrastructure` | EF, storage, FFmpeg, Pub/Sub (próximas entregas) |
| `src/Api` | Controllers `SystemApi/` + health |
| `docs/modelo-de-dados.md` | ER do serviço |
| `tests/UnitTests` | Gate Coverlet ≥ 80% line/branch |
| `tests/IntegrationTests` | HTTP + Testcontainers (próximas entregas) |

## Comandos

```bash
dotnet restore processamento-service.sln
dotnet build processamento-service.sln -c Release
dotnet test tests/UnitTests/UnitTests.csproj -c Release \
  /p:CollectCoverage=true \
  /p:CoverletOutputFormat=cobertura \
  /p:Include=[Domain]*%2c[Application]* \
  /p:Threshold=80 \
  /p:ThresholdType=line%2Cbranch \
  /p:ThresholdStat=minimum
```
