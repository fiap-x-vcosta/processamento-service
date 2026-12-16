# Modelo de dados — `processamento-service`

Persistência: PostgreSQL (Cloud SQL na GCP; Postgres local nos testes). Object storage: bucket frio `fiap-x-processamento-frames` (frames temporários + zip). Outbox/inbox conforme [ADR 003](https://github.com/fiap-x-vcosta/docs/blob/main/adrs/003-outbox-inbox.md). Checkpoint/lease conforme [ADR 004](https://github.com/fiap-x-vcosta/docs/blob/main/adrs/004-processamento-checkpoint-retomada.md). Progresso canônico neste Postgres ([ADR 002](https://github.com/fiap-x-vcosta/docs/blob/main/adrs/002-progresso-cache-bff.md)).

Thumbs de catálogo **não** moram aqui — só em `upload` ([ADR 001](https://github.com/fiap-x-vcosta/docs/blob/main/adrs/001-storage-multi-tier.md)).

## Processamento

Controle do ciclo de extração por `videoId` (exclusão via lease). **Sem triagem e sem ffprobe neste serviço:** `TotalFrames` chega no handoff (`upload-video-atualizado` persistência/sucesso); o worker só extrai, faz checkpoint e publica status.

| Coluna | Tipo | Regras |
|--------|------|--------|
| `VideoId` | `uuid` | PK; mesmo id do vídeo em `upload` |
| `UserId` | `uuid` | dono |
| `Status` | `smallint` | enum numérico `StatusProcessamento` |
| `TotalFrames` | `int` | replicado do upload (frames da fonte); obrigatório na criação |
| `UltimoFrameProcessado` | `int` | `-1` = nenhum; senão índice **0-based na fonte** do último frame gravado no frio (`0`, `30`, `60`, …) |
| `Tentativas` | `int` | contagem de tentativas / reclaim |
| `DonoDoLease` | `text` null | id da instância do worker (ex. `{podName}:{instanceId}`) |
| `ValidoAte` | `timestamptz` null | expiração do lease; heartbeat renova |
| `MotivoFalha` | `text` null | falha de domínio |
| `SignedReadUrl` | `text` null | URL assinada do original (handoff); limpa ao terminal |
| `VideoDuracaoSegundos` | `double` null | duração da mídia replicada do upload; base das métricas de tempo por duração |
| `VideoTamanhoBytes` | `bigint` null | tamanho da mídia replicado do upload; base das métricas de tempo por tamanho |
| `CriadoEm` | `timestamptz` | UTC |
| `AtualizadoEm` | `timestamptz` | UTC |

Índices: `Status`; `(DonoDoLease, ValidoAte)` para reclaim.

`Status = ExtraindoFrames` = ciclo já iniciou (1º frame no frio + outbox `iniciado` na mesma transação). `CriandoZip` = extração concluída; outbox `criandoZip` antes de gerar o zip. `Enfileirado` = ainda sem `iniciado`.

Progresso (API): a partir de `UltimoFrameProcessado` e `TotalFrames` enquanto `ExtraindoFrames` (ex. proporção na linha do tempo da fonte). Em `CriandoZip` a listagem não exige N/total (UI indeterminada). Amostragem RF22 só define **quais** índices extrair; não há “estimativa” local.

Chaves de object storage **não** são colunas: derivadas de `VideoId` + índice na fonte.

### StatusProcessamento (persistido como número)

| Valor | Nome |
|------:|------|
| 0 | `Enfileirado` |
| 1 | `ExtraindoFrames` |
| 2 | `CancelamentoSolicitado` |
| 3 | `Sucesso` |
| 4 | `Falha` |
| 5 | `Cancelado` |
| 6 | `CriandoZip` |

Wire Pub/Sub: `iniciado` / `criandoZip` / `sucesso` / `falha` / `cancelado` ([catálogo](https://github.com/fiap-x-vcosta/docs/blob/main/eventos/02_processamento-video-atualizado.md)).

### Chaves de object storage (frio `fiap-x-processamento-frames`)

- Frame: `{videoId}/frames/{indiceFonte}.jpg` (`indiceFonte` 0-based na fonte: `0`, `30`, `60`, …)
- Zip: `{videoId}/frames.zip`

Frames removidos ao concluir o ciclo (RF19); zip permanece 7 dias após sucesso (RF23).

### Amostragem, checkpoint e lease

- **Amostragem (RF22):** `Processamento.FramesPorAmostra = 30` — índices na fonte `0`, `30`, `60`, … até cobrir `TotalFrames`. Não é env; não é triagem.
- **Checkpoint:** `Checkpoint__EveryNFrames` = amostras entre commits no Postgres (default **`10`**). Independente de `FramesPorAmostra`.
- **Claim atômico:** `SELECT … FOR UPDATE SKIP LOCKED` com lease livre/expirado (ou mesmo dono) para dois workers não claimarem o mesmo `videoId`. O método de domínio sozinho não serializa processos.
- **Handoff:** `upload-video-atualizado` (persistência/sucesso) carrega `totalFrames` e `signedReadUrl`.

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
