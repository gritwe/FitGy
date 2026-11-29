using System.ComponentModel.DataAnnotations;

namespace FitGy.DTOs;

public sealed record AccessRequest([Required] bool? Locked);
