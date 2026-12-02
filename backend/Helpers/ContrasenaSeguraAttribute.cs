using System.ComponentModel.DataAnnotations;
using System.Text;

namespace NobleStep.Api.Helpers;

[AttributeUsage(AttributeTargets.Property)]
public sealed class ContrasenaSeguraAttribute : ValidationAttribute
{
    public const string Mensaje = "La contraseña debe tener al menos 12 caracteres y no superar 72 bytes UTF-8.";
    public static bool EsValida(string? value) => !string.IsNullOrWhiteSpace(value) && value.Length >= 12 && Encoding.UTF8.GetByteCount(value) <= 72;
    public bool Opcional { get; set; }
    public override bool IsValid(object? value) => value is string text ? (Opcional && text.Length == 0) || EsValida(text) : Opcional && value == null;
    public override string FormatErrorMessage(string name) => Mensaje;
}
