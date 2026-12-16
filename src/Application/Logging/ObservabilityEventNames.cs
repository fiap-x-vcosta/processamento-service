namespace Application.Logging;

public static class ObservabilityEventNames
{
    public const string HandoffAceito = "processamento.handoff.aceito";

    public const string JobIniciado = "processamento.job.iniciado";

    public const string FaseExtraindoFrames = "processamento.fase.extraindo_frames";

    public const string FaseCriandoZip = "processamento.fase.criando_zip";

    public const string JobSucesso = "processamento.job.sucesso";

    public const string JobFalha = "processamento.job.falha";

    public const string JobCancelado = "processamento.job.cancelado";

    public const string JobLeasePerdido = "processamento.job.lease_perdido";

    public const string CancelamentoAceito = "processamento.cancelamento.aceito";

    public const string TempLimpezaFalhou = "processamento.temp.limpeza_falhou";

    public const string WorkerLoopFalhou = "processamento.worker.loop_falhou";

    public const string WorkerOutboxFalhou = "processamento.worker.outbox_falhou";
}
