using ClubIt.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ClubIt.Infrastructure.Persistence.Configurations;

internal class ShareGroupConfiguration : IEntityTypeConfiguration<ShareGroup>
{
    public void Configure(EntityTypeBuilder<ShareGroup> builder)
    {
        builder.Property(g => g.JoinCode).HasMaxLength(16).IsRequired();
        builder.HasIndex(g => g.JoinCode).IsUnique();
    }
}

internal class ShareMemberConfiguration : IEntityTypeConfiguration<ShareMember>
{
    public void Configure(EntityTypeBuilder<ShareMember> builder)
    {
        builder.Property(m => m.DisplayName).HasMaxLength(60).IsRequired();
        builder.Property(m => m.TokenHash).HasMaxLength(64).IsRequired();
        builder.Property(m => m.CouponsJson).IsRequired();
        builder.HasIndex(m => m.TokenHash).IsUnique();

        builder.HasOne(m => m.Group)
            .WithMany(g => g.Members)
            .HasForeignKey(m => m.GroupId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

internal class UserWalletConfiguration : IEntityTypeConfiguration<UserWallet>
{
    public void Configure(EntityTypeBuilder<UserWallet> builder)
    {
        builder.HasKey(w => w.UserId);
        builder.Property(w => w.DataJson).IsRequired();
    }
}
