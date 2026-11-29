using Microsoft.EntityFrameworkCore;
using Zalek360.Domain.Common;
using Zalek360.Infrastructure.Persistence;

namespace Zalek360.Infrastructure.Repositories;

/// <summary>
/// Próxima referência gerada (PRD-0001/MP-0001). No PostgreSQL usa a sequência (atômica, sem MAX()+1) e pula números
/// já ocupados por referências editadas manualmente. Fora dele (SQLite dos testes) usa o maior número existente + 1.
/// </summary>
internal static class GeradorReferencias
{
    private const int TentativasMaximas = 1000;

    public static async Task<string> ProximaAsync(ZalekDbContext db, string sequencia, string prefixo, IQueryable<string> existentes, CancellationToken ct)
    {
        if (db.Database.IsNpgsql())
        {
            for (var i = 0; i < TentativasMaximas; i++)
            {
                // O nome da sequência é uma constante interna (não há entrada do usuário no SQL).
                var numero = (await db.Database.SqlQueryRaw<long>("SELECT nextval('" + sequencia + "') AS \"Value\"").ToListAsync(ct))[0];
                var candidata = Referencias.Formatar(prefixo, numero);
                if (!await existentes.AnyAsync(r => r == candidata, ct)) return candidata;
            }
            throw new InvalidOperationException("Não foi possível gerar uma referência livre para " + prefixo);
        }
        var maior = (await existentes.Where(r => r.StartsWith(prefixo)).ToListAsync(ct))
            .Select(r => Referencias.NumeroGerado(prefixo, r) ?? 0).DefaultIfEmpty(0).Max();
        return Referencias.Formatar(prefixo, maior + 1);
    }
}
