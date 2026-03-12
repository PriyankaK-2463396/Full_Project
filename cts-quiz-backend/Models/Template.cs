using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace cts_quiz_backend.Models;

[Table("Templates")]
public class Template
{
    [Key]
    [Column("template_id")]
    public int TemplateId { get; set; }

    [Column("template_name")]
    [Required, MaxLength(255)]
    public string TemplateName { get; set; } = string.Empty;

    [Column("template_type")]
    [MaxLength(100)]
    public string? TemplateType { get; set; }

    [Column("template_config")]
    public string? TemplateConfig { get; set; }

    [Column("created_by")]
    public int CreatedBy { get; set; }

    [Column("status")]
    [MaxLength(50)]
    public string Status { get; set; } = "Draft"; // Draft or Published

    [Column("created_at")]
    public DateTime? CreatedAt { get; set; } = DateTime.UtcNow;

    [Column("updated_at")]
    public DateTime? UpdatedAt { get; set; } = DateTime.UtcNow;

    // Note: Navigation to Questions removed to fix EF relationship issue
    // Template and Quiz are separate entities for now
}