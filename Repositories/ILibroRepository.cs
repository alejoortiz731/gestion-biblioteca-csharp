using System.Collections.Generic;
using SystemBooks.Models;

namespace SystemBooks.Repositories
{
    public interface ILibroRepository
    {
        long Crear(Libro libro);
        IReadOnlyList<Libro> ObtenerTodos();
        Libro? ObtenerPorId(long id);
        Libro? ObtenerPorIsbn(string isbn);
        bool Actualizar(Libro libro, string? isbnAnterior = null);
        bool Eliminar(long id);
    }
}