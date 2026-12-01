using System;

namespace SystemBooks.Models
{
    public class OperacionPrestamoException : Exception
    {
        public OperacionPrestamoException(string mensaje) : base(mensaje) { }
        public OperacionPrestamoException(string mensaje, Exception innerException) : base(mensaje, innerException) { }
    }

    public class LibroNoDisponibleException : OperacionPrestamoException
    {
        public LibroNoDisponibleException(string mensaje) : base(mensaje) { }
    }

    public class UsuarioInactivoException : OperacionPrestamoException
    {
        public UsuarioInactivoException(string mensaje) : base(mensaje) { }
    }

    public class PrestamoInvalidoException : OperacionPrestamoException
    {
        public PrestamoInvalidoException(string mensaje) : base(mensaje) { }
    }
}