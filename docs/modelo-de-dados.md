# Modelo de dados — `processamento-service`

Persistência: PostgreSQL (Cloud SQL na GCP; Postgres local nos testes). Object storage: bucket frio `fiap-x-processamento-frames` (frames temporários + zip). Outbox/inbox conforme [ADR 003](https://github.com/fiap-x-vcosta/docs/blob/main/adrs/003-outbox-inbox.md). Checkpoint/lease conforme [ADR 004](https://github.com/fiap-x-vcosta/docs/blob/main/adrs/004-processamento-checkpoint-retomada.md). Progresso canônico neste Postgres ([ADR 002](https://github.com/fiap-x-vcosta/docs/blob/main/adrs/002-progresso-cache-bff.md)).

Thumbs de catálogo **não** moram aqui — só em `upload` ([ADR 001](https://github.com/fiap-x-vcosta/docs/blob/main/adrs/001-storage-multi-tier.md)).

## Processamento

Controle do ciclo de extração por `videoId` (exclusão via lease).

| Coluna | Tipo | Regras |
|--------|------|--------|
| `VideoId` | `uuid` | PK; mesmo id do vídeo em `upload` |
| `UserId` | `uuid` | dono |
| `Status` | `smallint` | enum numérico `StatusProcessamento` |
| `TotalFramesEstimado` | `int` null | preenchido após inspeção da fonte |
| `UltimoFrameConfirmado` | `int` | `-1` = nenhum; senão índice 0-based do último frame no frio |
| `Tentativas` | `int` | contagem de tentativas / reclaim |
| `DonoDoLease` | `text` null | id estável do worker que segura o lease (ex. `{podName}:{instanceId}`) |
| `ValidoAte` | `timestamptz` null | expiração do lease; heartbeat renova |
| `MotivoFalha` | `text` null | falha de domínio |
| `CriadoEm` | `timestamptz` | UTC |
| `AtualizadoEm` | `timestamptz` | UTC |

Índices: `Status`; `(DonoDoLease, ValidoAte)` para reclaim.

`Status = Processando` é a verdade de que o ciclo já **iniciou** (1º frame no frio + outbox `iniciado` na mesma transação de aplicação). Enquanto `Enfileirado`, ainda não houve `iniciado`.

Chaves de object storage **não** são colunas: derivadas de `VideoId`.

### StatusProcessamento (persistido como número)

| Valor | Nome |
|------:|------|
| 0 | `Enfileirado` |
| 1 | `Processando` |
| 2 | `CancelamentoSolicitado` |
| 3 | `Sucesso` |
| 4 | `Falha` |
| 5 | `Cancelado` |

### Chaves de object storage (frio `fiap-x-processamento-frames`)

- Frame: `{videoId}/frames/{indice}.jpg` (`indice` 0-based)
- Zip: `{videoId}/frames.zip`

Frames são removidos ao concluir o ciclo (RF19); zip permanece 7 dias após sucesso (RF23).

### Checkpoint e amostragem

- **Amostragem (RF22):** 1 frame extraído a cada 30 frames da fonte (`AmostragemFrames.FramesFontePorFrameExtraido = 30`).
- **Checkpoint:** commit periódico no Postgres após objetos confirmados no frio. Configuração `Checkpoint:EveryNFrames` (env `Checkpoint__EveryNFrames`), default `1`.
- **Lease:** claim atômico no Postgres (Parte 3) — `UPDATE … WHERE` lease livre/expirado; o método de domínio sozinho não serializa dois pods.

## Outbox

| Coluna | Tipo | Regras |
|--------|------|--------|
| `Id` | `uuid` | PK |
| `EventId` | `uuid` | idempotência do envelope |
| `Type` | `text` | nome do tópico / tipo do catálogo |
| `Version` | `int` | versão do contrato |
| `OccurredAt` | `timestamptz` | UTC |
| `Payload` | `jsonb` | envelope completo |
| `PublishedAt` | `timestamptz` null | preenchido pelo relay após publish |

Publica: `processamento-video-atualizado` (worker) e `cancelamento-solicitado` (api).

## Inbox

| Coluna | Tipo | Regras |
|--------|------|--------|
| `EventId` | `uuid` | PK / unique |
| `ProcessedAt` | `timestamptz` | UTC |

Consome: `upload-video-atualizado` (`etapa=persistencia`, `resultado=sucesso`) e `cancelamento-solicitado`.
