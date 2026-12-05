using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Ouranos.Pantheon.Modules.Hermes.Shared.Domain.Conversations;
using Ouranos.Pantheon.Modules.Shared.Contract.Infra.Postgres.Converters;
using Ouranos.Pantheon.Modules.Shared.Contract.Infra.Postgres.Extensions;

namespace Ouranos.Pantheon.Modules.Hermes.Shared.Database.ModelConfigurations;

public sealed class MessageConfiguration : IEntityTypeConfiguration<Message>
{
    public void Configure(EntityTypeBuilder<Message> builder)
    {
        builder.HasKey(m => m.Id);

        builder.Property(m => m.Id).HasIdConversion();
        builder.Property(m => m.ConversationId).HasIdConversion();
        builder.Property(m => m.ParentId).HasConversion<IdConverter<Message>>();

        // Deleting a message deletes the branches that grow from it.
        builder
            .HasOne<Message>()
            .WithMany()
            .HasForeignKey(m => m.ParentId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(m => new { m.ConversationId, m.SortOrder });

        builder.Property(m => m.Role).HasConversion<string>();

        builder
            .HasMany(m => m.Parts)
            .WithOne()
            .HasForeignKey(p => p.MessageId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
