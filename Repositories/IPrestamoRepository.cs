using System.Collections.Generic;
using SystemBooks.Models;

namespace SystemBooks.Repositories
{
    public interface IPrestamoRepository
    {
        long Crear(Prestamo prestamo, long libroId, long usuarioId);
        IReadOnlyList<Prestamo> ObtenerTodos();
        Prestamo? ObtenerPorId(long id);
        bool Actualizar(Prestamo prestamo, long? libroId = null, long? usuarioId = null);
        bool Eliminar(long id);
    }
}