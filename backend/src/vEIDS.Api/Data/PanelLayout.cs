using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace vEIDS.Api.Data;

[Table("panel_layouts")]
[Index(nameof(LayoutName), nameof(UserId), IsUnique = true)]
public sealed class PanelLayout
{
    [Column("id")] public int Id { get; set; }
    [Column("layout_name")] public required string LayoutName { get; set; }
    [Column("user_id")] public int UserId { get; set; }
    public User User { get; set; } = null!;
}
