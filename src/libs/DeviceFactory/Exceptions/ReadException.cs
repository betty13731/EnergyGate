using EnergyGate.Domen;
using System;
using System.Collections.Generic;
using System.Runtime.Serialization;
using System.Text;

namespace EnergyGate.Exceptions;

public class ReadException : Exception
{
    public string ReadError { get; set; } = "Ошибка обмена";
    public ReadException(string error)
    {
        ReadError = error;
    }

    public ReadException(string error,string message) : base(message)
    {
        ReadError = error;
    }

    public ReadException(string error,string message, Exception innerException) : base(message, innerException)
    {
        ReadError = error;
    }
}
