namespace EnergyGate.Exceptions;

/// <summary>Представляет ошибку при чтении данных с устройства.</summary>
public class ReadException : Exception
{
    public string ReadError { get; set; } = "Ошибка обмена";
    public ReadException(string error) => ReadError = error;
    public ReadException(string error,string message) : 
        base(message) => ReadError = error;

    public ReadException(string error,string message, Exception innerException) : 
        base(message, innerException)
      => ReadError = error;
}
