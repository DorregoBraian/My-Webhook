namespace My_Webhook.IServices
{
    // Proporciona el texto limpio de uno de los CV locales.
    public interface ICurriculumProvider
    {
        string ObtenerTexto(DTOs.TipoCv tipo);
    }
}
