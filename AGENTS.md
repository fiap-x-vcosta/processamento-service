# Guia para agentes — `processamento-service` (FIAP X)

Bounded context de processamento do sistema FIAP X (`processamento-api` + `processamento-worker-inbox` + `processamento-worker`). Org [`fiap-x-vcosta`](https://github.com/fiap-x-vcosta).

## Antes de mudar código

1. Não inventar requisito fora do [`docs`](https://github.com/fiap-x-vcosta/docs) + decisões já publicadas na org.
2. **Git:** nunca commit/push direto em `main` — branch → PR → merge humano (ver [`.cursor/rules/git-workflow.mdc`](.cursor/rules/git-workflow.mdc)).
3. Naming: proibida a string que combina o produto com “videos” em camel/kebab/snake. Preferir `fiap-x`, `processamento`, `midia`, `frames`.
4. README autocontido na org — sem links para material fora do Git da org.
5. Canon de produto: [`fiap-x-vcosta/docs`](https://github.com/fiap-x-vcosta/docs). **ADRs só no `docs`** — não criar `docs/adrs/` neste repo.
6. Thumbs de catálogo **não** neste serviço — só frames temporários + zip no frio próprio.

## Layout

| Peça | Papel |
|------|--------|
| `src/Domain` | Entidade `Processamento`, `StatusProcessamento`, lease/checkpoint, outbox/inbox |
| `src/Application` | UseCases MediatR + ports + `CheckpointOptions` / `WorkerOptions` |
| `src/Infrastructure` | EF Core, GCS, FFmpeg, outbox/inbox, Pub/Sub |
| `src/Api` | Controllers `SystemApi/`, health, Swagger |
| `tests/UnitTests` | Unitários (gate Coverlet 80% line/branch) |
| `tests/IntegrationTests` | HTTP + Testcontainers |
| `docs/modelo-de-dados.md` | ER + chaves de object storage |
| `terraform/` | Cloud SQL + bucket frio + Pub/Sub sub/DLQ + SM |
| `k8s/` | API + worker-inbox + worker (mesma imagem), ClusterIP, WI, HPA da API + ScaledObject do worker; sem HTTPRoute público |
| `Dockerfile` | BuildKit + secret `nuget_token` + ffmpeg |
| `.github/workflows/` | `ci-dotnet` + `ci-terraform`; `build-push`; `deploy` / `tf-*` manuais |
| `nuget.config` | `building-blocks` → GitHub Packages (`%NUGET_AUTH_TOKEN%`) |

Dependências apontam para dentro. Sem comentários narrativos em C#. Sem HTTPRoute público. Apply/destroy/deploy GCP só com confirmação humana. Smoke canônico via e2e.

## Comandos

```bash
export NUGET_AUTH_TOKEN=… # PAT read:packages (GitHub Packages) — quando Infrastructure consumir building-blocks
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

cd terraform
terraform fmt -check
terraform init -backend=false
terraform validate
```
