# ADR 002: Escala do `processamento-worker` com KEDA

**Data:** 17 de dezembro de 2026  
**Status:** Aceito  
**Autores:** Victor Costa

Canon de produto (RF/RNF): [`docs`](https://github.com/fiap-x-vcosta/docs). Checkpoint/lease: [ADR 001](001-checkpoint-retomada.md).

## 1. Contexto e Problema

O sistema processa **mais de um vídeo ao mesmo tempo** ([RF09](https://github.com/fiap-x-vcosta/docs/blob/main/especificacao/02_requisitos-funcionais.md)). O HPA por CPU/memória no `processamento-worker` não reflete a profundidade da fila de jobs no Postgres e mantém réplica ociosa na janela de demo.

O problema a ser resolvido é: **Como escalar o worker sob demanda pela fila real de processamento, inclusive até zero réplicas quando não há trabalho, sem deadlock no handoff?**

## 2. Decisão

- **KEDA** no cluster GKE Autopilot (`infra-k8s`), instalado no ciclo `tf-apply` / `demo-up` e removido com o cluster no `demo-down`.
- **Métrica:** profundidade de fila no Postgres de `processamento` — contagem de linhas **claimáveis** (mesma regra do claim do worker): status ∈ `Enfileirado` / `ExtraindoFrames` / `CriandoZip` / `CancelamentoSolicitado` **e** lease ausente ou expirado. **Não** usar undelivered do Pub/Sub como critério principal.
- **Scaler:** PostgreSQL do KEDA. Connection string do scaler usa o **IP privado** do Cloud SQL (pods do operator na VPC). A app do worker continua com `Host=127.0.0.1` + Cloud SQL Auth Proxy.
- **Réplicas:** `minReplicaCount = 0`, `maxReplicaCount = 10`. HPA por CPU/memória do **worker** é removido; o HPA da `processamento-api` permanece.
- **Handoff na API:** o consumer de `upload-video-atualizado` (`persistencia`/`sucesso`) e o aceite do handoff (inbox + registro `Enfileirado`) rodam na **`processamento-api`** (sempre ≥ 1 réplica). Assim a fila no Postgres existe antes do scale-up e o scale-to-zero não impede novos jobs.
- **Worker:** claim (`FOR UPDATE SKIP LOCKED`), FFmpeg, checkpoint, outbox de `processamento-video-atualizado`, consumer de `cancelamento-solicitado` ([ADR 001](001-checkpoint-retomada.md)).
- **Hosting:** `Hosting__RunHandoffConsumer=true` na API; `Hosting__RunWorkers=true` no worker (sem handoff).
- **Compose local:** réplicas fixas; sem KEDA.

## 3. Justificativa

- Alinha escala ao trabalho real (RF09) e corta custo ocioso na demo (min = 0).
- Handoff na API evita deadlock: sem pod de worker, ninguém criaria `Enfileirado` se o consumer vivesse só no worker.
- Fila no Postgres é a mesma fonte do lease/claim; evita acoplar escala ao lag do Pub/Sub.

## 4. Alternativas Consideradas

- **HPA só por CPU:** simples; não escala com fila parada em I/O e não desce a zero.
- **KEDA por undelivered Pub/Sub:** acorda com mensagem; não mede jobs já enfileirados/reclaim no Postgres.
- **Dois deployments** (inbox sempre on + FFmpeg sob KEDA): resolve o zero; mais ops que mover o handoff para a API já existente.
- **minReplicas = 1** com KEDA só para scale-out: evita deadlock sem mover o consumer; mantém custo ocioso.

## 5. Consequências

### Positivas

- Paralelismo sob fila com teto explícito (10).
- Idle ~zero no worker quando a fila está vazia.
- API continua leve: handoff é I/O + INSERT, sem FFmpeg.

### Negativas / Riscos (Mitigações)

- **Operator KEDA na janela de demo.**
  - *Mitigação:* instala/remove com o cluster; custo ≈ pods pequenos do operator.
- **Secret/connection string do scaler distinta da app.**
  - *Mitigação:* chave dedicada no Secret Manager / Secret k8s; nunca `127.0.0.1` no scaler.
- **Latência cold-start** (0 → 1) até o primeiro claim.
  - *Mitigação:* aceitável na demo; activation por COUNT ≥ 1.
