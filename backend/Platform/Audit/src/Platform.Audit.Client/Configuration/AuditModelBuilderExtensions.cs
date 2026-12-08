using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Platform.Audit.Client.Configuration;

/// <summary>
/// Declares auditing in a service's EF Core configuration (Infrastructure), the equivalent of <see cref="AuditableAttribute"/>
/// and <see cref="NotAuditedAttribute"/> for entities whose domain project must not reference this package:
/// <code>
/// builder.IsAuditable(c => c.Name);                                 // [Auditable(Label = nameof(Name))]
/// builder.Property(c => c.UpdatedAtUtc).IsNotAudited();             // [NotAudited] on a property
/// builder.OwnsOne(u => u.Credential, c => { c.IsNotAudited(); });   // [NotAudited] on an owned type
/// builder.Navigation(r => r.PermissionEntries).HasAuditName("Permissions");
/// </code>
/// </summary>
public static class AuditModelBuilderExtensions
{
    /// <summary>Audits this entity (an aggregate root). <paramref name="label"/>: property that names the record.</summary>
    public static EntityTypeBuilder<TEntity> IsAuditable<TEntity>(
        this EntityTypeBuilder<TEntity> builder, Expression<Func<TEntity, object?>>? label = null)
        where TEntity : class
    {
        builder.HasAnnotation(AuditAnnotations.Auditable, true);
        if (label is not null)
        {
            builder.HasAnnotation(AuditAnnotations.Label, MemberName(label));
        }

        return builder;
    }

    /// <summary>Never records this property.</summary>
    public static TBuilder IsNotAudited<TBuilder>(this TBuilder builder)
        where TBuilder : PropertyBuilder
    {
        builder.HasAnnotation(AuditAnnotations.NotAudited, true);
        return builder;
    }

    /// <summary>Never records this owned type (none of its properties).</summary>
    public static OwnedNavigationBuilder<TOwner, TDependent> IsNotAudited<TOwner, TDependent>(this OwnedNavigationBuilder<TOwner, TDependent> builder)
        where TOwner : class
        where TDependent : class
    {
        builder.HasAnnotation(AuditAnnotations.NotAudited, true);
        return builder;
    }

    /// <summary>Records a child collection or owned type under <paramref name="name"/> instead of the navigation's name.</summary>
    public static TBuilder HasAuditName<TBuilder>(this TBuilder builder, string name)
        where TBuilder : NavigationBuilder
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        builder.HasAnnotation(AuditAnnotations.Name, name);
        return builder;
    }

    private static string MemberName<TEntity>(Expression<Func<TEntity, object?>> expression)
    {
        var body = expression.Body is UnaryExpression { NodeType: ExpressionType.Convert } convert ? convert.Operand : expression.Body;
        return body is MemberExpression { Expression: ParameterExpression } member
            ? member.Member.Name
            : throw new ArgumentException("The label must be a property of the entity, e.g. c => c.Name.", nameof(expression));
    }
}
