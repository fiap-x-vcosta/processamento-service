# processamento-service

Bounded context de processamento de mídia do sistema FIAP X: `processamento-api` + `processamento-worker-inbox` + `processamento-worker`. Org [`fiap-x-vcosta`](https://github.com/fiap-x-vcosta).

Canon de produto: [`docs`](https://github.com/fiap-x-vcosta/docs).

## Escopo

- Split api/worker ([ADR 004](https://github.com/fiap-x-vcosta/docs/blob/main/adrs/004-processamento-checkpoint-retomada.md))
- Progresso canônico no Postgres ([ADR 002](https://github.com/fiap-x-vcosta/docs/blob/main/adrs/002-progresso-cache-bff.md))
- Bucket próprio frio `fiap-x-processamento-frames` (frames + zip) — [ADR 001](https://github.com/fiap-x-vcosta/docs/blob/main/adrs/001-storage-multi-tier.md)
- Outbox/inbox ([ADR 003](https://github.com/fiap-x-vcosta/docs/blob/main/adrs/003-outbox-inbox.md))
- Escala do worker de FFmpeg com KEDA pela fila Postgres; handoff em `processamento-worker-inbox` ([ADR 007](https://github.com/fiap-x-vcosta/docs/blob/main/adrs/007-keda-processamento-worker.md))
- Amostragem RF22: `FramesPorAmostra = 30` (`0`, `30`, `60`, …); `TotalFrames` vem do upload (sem ffprobe neste serviço)
- Checkpoint: `Checkpoint__EveryNFrames` (default `10` amostras entre commits)
- Inbox: handoff `upload-video-atualizado` (`persistencia`/`sucesso`) → `Enfileirado` (replicas = 1)
- Worker: claim `FOR UPDATE SKIP LOCKED`, FFmpeg amostragem, zip + limpeza de frames (RF19); consumer `cancelamento-solicitado`
- **Sem** thumbs de catálogo e **sem** GET frame — thumbs só em `upload`
- **Sem smoke próprio** — smoke via e2e
- **Sem HTTPRoute público** — acesso via `bff` / chamadas internas

## Layout

| Peça | Papel |
|------|--------|
| `src/Domain` | `Processamento`, lease/checkpoint, outbox/inbox, amostragem |
| `src/Application` | UseCases MediatR + options (`CheckpointOptions`, `WorkerOptions`) |
| `src/Infrastructure` | EF, GCS, FFmpeg, consumers, outbox relay, worker lease |
| `src/Api` | Controllers `SystemApi/` (progresso, zip, cancelamento) + health |
| `docs/modelo-de-dados.md` | ER do serviço |
| `docs/requestly/` | Collection SystemApi local (sem environments) |
| `docker-compose.yml` | Postgres + fake-gcs + Pub/Sub + api / worker-inbox / worker |
| `tests/UnitTests` | Gate Coverlet ≥ 80% line/branch |
| `tests/IntegrationTests` | HTTP + Testcontainers |

## SystemApi

- `GET /system/processamento/videos/{videoId}/progresso?userId=` — progresso canônico (dono)
- `GET /system/processamento/videos/{videoId}/zip?userId=` — URL assinada do zip (só sucesso + dono)
- `POST /system/processamento/videos/{videoId}/cancelamento` — body `{ videoId, userId }` → outbox `cancelamento-solicitado`
- Auth: header `X-Service-Key` (`ServiceAuth:Key`)
- Sem GET frame/thumbs

## Comandos

```bash
export NUGET_AUTH_TOKEN=… # PAT read:packages (GitHub Packages)
dotnet restore processamento-service.sln
dotnet build processamento-service.sln -c Release
dotnet test tests/UnitTests/UnitTests.csproj -c Release \
  /p:CollectCoverage=true \
  /p:CoverletOutputFormat=cobertura \
  /p:Include=[Domain]*%2c[Application]*%2c[Infrastructure]*%2c[Api]* \
  /p:ExcludeByFile=**/Program.cs%2c**/ServiceCollectionExtensions.cs%2c**/WebApplicationExtensions.cs%2c**/Migrations/**/*.cs%2c**/GcsObjectStorage.cs%2c**/OutboxRelayHostedService.cs%2c**/ProcessamentoWorkerHostedService.cs%2c**/HttpOriginalDownloader.cs%2c**/UploadVideoAtualizadoConsumer.cs%2c**/CancelamentoSolicitadoConsumer.cs%2c**/AppDbContextFactory.cs \
  /p:Threshold=80 \
  /p:ThresholdType=line%2Cbranch \
  /p:ThresholdStat=minimum
dotnet test tests/IntegrationTests/IntegrationTests.csproj -c Release

cp .env.example .env
# preencher NUGET_AUTH_TOKEN
docker compose --profile app up -d --build
curl -fsS http://localhost:8083/processamento/health
```

## Kubernetes

- Namespace `fiap-x`; Service ClusterIP `processamento-api`; Workload Identity KSA→GSA `processamento-service@fiap-x-vcosta.iam.gserviceaccount.com`
- Três Deployments, **mesma imagem** `processamento-service`:
  - `processamento-api` — SystemApi + migrate (`Hosting__RunWorkers=false`); **sem** Pub/Sub
  - `processamento-worker-inbox` — handoff (`Hosting__RunHandoffConsumer=true`); **replicas = 1**
  - `processamento-worker` — claim/FFmpeg/outbox + cancel (`Hosting__RunWorkers=true`); escala KEDA **0..10**
- Sidecars: Cloud SQL Auth Proxy (privado) + Datadog agent
- **Sem** `HTTPRoute` / `HealthCheckPolicy` — API só interna (entrada pública = `/bff`)
- Deploy manual (`workflow_dispatch`) sincroniza Secret a partir de org secrets + SM `processamento-service-app-config`; aplica os Deployments + ScaledObject; smoke `in-cluster` no health da API
- Orquestração canônica da janela = e2e `demo-up` / `demo-down` (operator KEDA sobe com `infra-k8s`)

## Infra GCP (Terraform)

- Cloud SQL Postgres 16 privada (`db-f1-micro`, ZONAL, backups off); database/usuário `processamento`
- Bucket Standard (ADR 001): `fiap-x-processamento-frames` (frio) + access logs; IAM `objectUser` + `serviceAccountTokenCreator` na SA `processamento-service`
- Pub/Sub: publisher em `processamento-video-atualizado` e `cancelamento-solicitado`; subscription de handoff `processamento-upload-video-atualizado` (filtro `etapa = "persistencia" AND resultado = "sucesso"`, consumida pelo **inbox**) e `processamento-cancelamento-solicitado` (worker) + DLQs (tópicos sobem com [`infra-events`](https://github.com/fiap-x-vcosta/infra-events))
- Secret Manager `processamento-service-app-config` (JSON): `ConnectionStrings__DefaultConnection` (`Host=127.0.0.1` via Cloud SQL Auth Proxy) + `Keda__PostgresConnectionString` (URI com IP privado do Cloud SQL, `sslmode=require`)
- Apply/destroy: workflows manuais `tf-apply` / `tf-destroy` (custo; destruir após validar)
- Deploy GKE + smoke canônico: orquestração e2e

```bash
cd terraform
terraform fmt -check
terraform init -backend=false
terraform validate
```
