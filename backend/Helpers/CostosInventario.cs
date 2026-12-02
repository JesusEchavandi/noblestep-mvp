namespace NobleStep.Api.Helpers;

public static class CostosInventario
{
    public static decimal? PromediarRecepcion(long unidadesExistentes, decimal? costoExistente,
        int unidadesRecibidas, decimal costoRecibido)
    {
        if (unidadesExistentes == 0) return decimal.Round(costoRecibido, 6);
        if (!costoExistente.HasValue) return null;
        return decimal.Round(
            (unidadesExistentes * costoExistente.Value + unidadesRecibidas * costoRecibido) /
            (unidadesExistentes + unidadesRecibidas), 6);
    }
}
