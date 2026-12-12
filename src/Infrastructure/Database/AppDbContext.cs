using Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Database;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Processamento> Processamentos => Set<Processamento>();

    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    public DbSet<InboxMessage> InboxMessages => Set<InboxMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        var processamentos = modelBuilder.Entity<Processamento>();
        processamentos.ToTable("processamentos");
        processamentos.HasKey(p => p.VideoId);
        processamentos.Property(p => p.UserId).IsRequired();
        processamentos.Property(p => p.Status).HasConversion<short>().IsRequired();
        processamentos.Property(p => p.TotalFrames).IsRequired();
        processamentos.Property(p => p.UltimoFrameProcessado).IsRequired();
        processamentos.Property(p => p.Tentativas).IsRequired();
        processamentos.Property(p => p.DonoDoLease);
        processamentos.Property(p => p.ValidoAte);
        processamentos.Property(p => p.MotivoFalha);
        processamentos.Property(p => p.SignedReadUrl);
        processamentos.Property(p => p.VideoDuracaoSegundos);
        processamentos.Property(p => p.VideoTamanhoBytes);
        processamentos.Property(p => p.CriadoEm).IsRequired();
        processamentos.Property(p => p.AtualizadoEm).IsRequired();
        processamentos.Ignore(p => p.ZipObjectKey);
        processamentos.Ignore(p => p.ProximoFrameFonte);
        processamentos.Ignore(p => p.ExtracaoCompleta);
        processamentos.Ignore(p => p.ProgressoPercentual);
        processamentos.HasIndex(p => p.Status);
        processamentos.HasIndex(p => new { p.DonoDoLease, p.ValidoAte });

        var outbox = modelBuilder.Entity<OutboxMessage>();
        outbox.ToTable("outbox");
        outbox.HasKey(o => o.Id);
        outbox.Property(o => o.EventId).IsRequired();
        outbox.Property(o => o.Type).HasMaxLength(200).IsRequired();
        outbox.Property(o => o.Version).IsRequired();
        outbox.Property(o => o.OccurredAt).IsRequired();
        outbox.Property(o => o.Payload).HasColumnType("jsonb").IsRequired();
        outbox.Property(o => o.PublishedAt);
        outbox.HasIndex(o => o.PublishedAt);

        var inbox = modelBuilder.Entity<InboxMessage>();
        inbox.ToTable("inbox");
        inbox.HasKey(i => i.EventId);
        inbox.Property(i => i.ProcessedAt).IsRequired();
    }
}
