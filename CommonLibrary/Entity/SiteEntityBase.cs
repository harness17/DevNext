namespace Dev.CommonLibrary.Entity;

/// <summary>数値の連番 Id を主キーに持つエンティティの土台。</summary>
public abstract class SiteEntityBase : EntityBase
{
    public long Id { get; set; }
}
