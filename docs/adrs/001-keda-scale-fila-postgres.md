# ADR 001 (serviço): KEDA por fila Postgres

**Data:** 17 de dezembro de 2026  
**Status:** Aceito  
**Autores:** Victor Costa

Canon de sistema: [ADR 007](https://github.com/fiap-x-vcosta/docs/blob/main/adrs/007-keda-processamento-worker.md) no repo `docs`.

## Decisão de implementação neste repo

- **`processamento-api`:** `Hosting__RunHandoffConsumer=true` — consumer `upload-video-atualizado` (`persistencia`/`sucesso`) + aceite do handoff (inbox / `Enfileirado`).
- **`processamento-worker`:** claim/FFmpeg/outbox + consumer `cancelamento-solicitado`; **sem** handoff.
- **K8s:** `ScaledObject` + `TriggerAuthentication` no worker; HPA só na API; worker `replicas: 0` sob KEDA.
- **Réplicas:** min `0`, max `10`.
- **Query do scaler:** COUNT de jobs claimáveis (status ∈ Enfileirado / ExtraindoFrames / CriandoZip / CancelamentoSolicitado e lease nulo ou expirado).
- **Secret do scaler:** connection string com **IP privado** do Cloud SQL (chave dedicada no SM / Secret k8s). App do pod continua `Host=127.0.0.1` + Cloud SQL Auth Proxy.
- **Compose local:** réplicas fixas; sem KEDA.
- **Operator KEDA:** ciclo do cluster em `infra-k8s` / `demo-up`.
