// ═══════════════════════════════════════════════════════════════════════════
// DocumentRepository — VERSIUNE EXTINSA
// Contine TOATE metodele existente (Retur - Lazăr) +
// metodele noi necesare pentru Incasare Client (Crenganiș)
//
// INSTRUCTIUNE PENTRU COLEGE:
// Inlocuiti DocumentRepository.cs cu acest fisier integral.
// Nu stergeti nicio metoda existenta — doar se adauga la sfarsit.
// ═══════════════════════════════════════════════════════════════════════════

using System;
using System.Collections.Generic;
using System.Data;
using Microsoft.Data.SqlClient;
using SIIP_Transilvania.Models;

namespace SIIP_Transilvania.Database
{
    public class DocumentRepository : AbstractRepository
    {
        // ══════════════════════════════════════════════════════════════════
        // METODE EXISTENTE — Retur (Lazăr Maria-Daniela) — NU MODIFICATI
        // ══════════════════════════════════════════════════════════════════

        // Returneaza facturile unui client cu rest disponibil > 0
        public List<FacturaClient> FindFacturiClientByCod(int codClient)
        {
            string sql = @"
                SELECT fc.Serie, fc.Numar, fc.DataDocument, fc.ValoareTotala,
                       fc.Scadenta, fc.TVA, fc.StareIncasare, fc.CodClient
                FROM FacturaClient fc
                WHERE fc.CodClient = @cod
                  AND fc.StareIncasare != 'Achitat'
                ORDER BY fc.DataDocument DESC";
            var dt = ExecuteQuery(sql, new[] { new SqlParameter("@cod", codClient) });
            var lista = new List<FacturaClient>();
            foreach (DataRow row in dt.Rows)
                lista.Add(MapFacturaClient(row));
            return lista;
        }

        // Returneaza facturile unui furnizor cu stare != Achitat
        public List<FacturaFurnizor> FindFacturiFurnizorByCod(int codFurnizor)
        {
            string sql = @"
                SELECT Serie, Numar, DataDocument, ValoareTotala, Scadenta, TVA, CodFurnizor
                FROM FacturaFurnizor
                WHERE CodFurnizor = @cod
                ORDER BY DataDocument DESC";
            var dt = ExecuteQuery(sql, new[] { new SqlParameter("@cod", codFurnizor) });
            var lista = new List<FacturaFurnizor>();
            foreach (DataRow row in dt.Rows)
                lista.Add(MapFacturaFurnizor(row));
            return lista;
        }

        // Salveaza FacturaRetur — decide automat INSERT sau UPDATE
        public FacturaRetur SaveFacturaRetur(FacturaRetur retur)
        {
            bool exists = FacturaReturExists(retur.Serie, retur.Numar);
            if (!exists)
                return CreateFacturaRetur(retur);
            else
                return UpdateStareFacturaRetur(retur);
        }

        private bool FacturaReturExists(string serie, string numar)
        {
            string sql = "SELECT COUNT(1) FROM FacturaRetur WHERE Serie=@s AND Numar=@n";
            var result = ExecuteScalar(sql, new[] {
                new SqlParameter("@s", serie),
                new SqlParameter("@n", numar)
            });
            return Convert.ToInt32(result) > 0;
        }

        private FacturaRetur CreateFacturaRetur(FacturaRetur r)
        {
            string sql = @"
                INSERT INTO FacturaRetur
                    (Serie, Numar, DataDocument, DataOperare, ValoareTotala,
                     ValoareRetur, MotivRetur, StareRetur, TipRetur,
                     CodClient, CodFurnizor, SerieFactInit, NumarFactInit)
                VALUES
                    (@serie, @numar, @data, GETDATE(), @valTot,
                     @valRet, @motiv, @stare, @tip,
                     @codClient, @codFurnizor, @serieInit, @numarInit)";
            ExecuteNonQuery(sql, new[] {
                new SqlParameter("@serie",       r.Serie),
                new SqlParameter("@numar",       r.Numar),
                new SqlParameter("@data",        r.DataDocument),
                new SqlParameter("@valTot",      r.ValoareTotala),
                new SqlParameter("@valRet",      r.ValoareRetur),
                new SqlParameter("@motiv",       (object)r.MotivRetur ?? DBNull.Value),
                new SqlParameter("@stare",       r.StareRetur),
                new SqlParameter("@tip",         r.TipRetur),
                new SqlParameter("@codClient",   (object)r.CodClient ?? DBNull.Value),
                new SqlParameter("@codFurnizor", (object)r.CodFurnizor ?? DBNull.Value),
                new SqlParameter("@serieInit",   (object)r.SerieFactInit ?? DBNull.Value),
                new SqlParameter("@numarInit",   (object)r.NumarFactInit ?? DBNull.Value)
            });
            return r;
        }

        private FacturaRetur UpdateStareFacturaRetur(FacturaRetur r)
        {
            string sql = "UPDATE FacturaRetur SET StareRetur=@stare, DataOperare=GETDATE() WHERE Serie=@s AND Numar=@n";
            ExecuteNonQuery(sql, new[] {
                new SqlParameter("@stare", r.StareRetur),
                new SqlParameter("@s",     r.Serie),
                new SqlParameter("@n",     r.Numar)
            });
            return r;
        }

        // Anuleaza un retur (seteaza StareRetur = 'Anulat')
        public void AnuleazaRetur(string serie, string numar)
        {
            string sql = "UPDATE FacturaRetur SET StareRetur='Anulat', DataOperare=GETDATE() WHERE Serie=@s AND Numar=@n";
            ExecuteNonQuery(sql, new[] {
                new SqlParameter("@s", serie),
                new SqlParameter("@n", numar)
            });
        }

        // Returneaza suma totala returnata pentru o factura (retururi neAnulate)
        public decimal GetSumaReturnata(string serie, string numar)
        {
            string sql = @"
                SELECT ISNULL(SUM(ValoareRetur), 0)
                FROM FacturaRetur
                WHERE SerieFactInit=@s AND NumarFactInit=@n AND StareRetur != 'Anulat'";
            var result = ExecuteScalar(sql, new[] {
                new SqlParameter("@s", serie),
                new SqlParameter("@n", numar)
            });
            return Convert.ToDecimal(result);
        }

        // Returneaza urmatorul numar disponibil pentru FacturaRetur
        public string GetNextNumarRetur()
        {
            string sql = "SELECT ISNULL(MAX(CAST(Numar AS INT)), 0) + 1 FROM FacturaRetur WHERE Serie='RET'";
            var result = ExecuteScalar(sql);
            return Convert.ToInt32(result).ToString("D3");
        }

        // Returneaza retururile unui partener, filtrate dupa tipRetur
        public List<FacturaRetur> FindRetururiByPartener(int codPartener, string tipRetur)
        {
            string colFK = tipRetur == "Client" ? "CodClient" : "CodFurnizor";
            string sql = $@"
                SELECT Serie, Numar, DataDocument, ValoareRetur, StareRetur, TipRetur,
                       CodClient, CodFurnizor, SerieFactInit, NumarFactInit
                FROM FacturaRetur
                WHERE {colFK} = @cod
                ORDER BY DataDocument DESC";
            var dt = ExecuteQuery(sql, new[] { new SqlParameter("@cod", codPartener) });
            var lista = new List<FacturaRetur>();
            foreach (DataRow row in dt.Rows)
                lista.Add(MapFacturaRetur(row));
            return lista;
        }

        // Totaluri luna curenta pentru retururi (neAnulate)
        public (decimal total, int nr) GetTotaluriLunaRetur()
        {
            string sql = @"
                SELECT ISNULL(SUM(ValoareRetur), 0), COUNT(*)
                FROM FacturaRetur
                WHERE MONTH(DataDocument) = MONTH(GETDATE())
                  AND YEAR(DataDocument)  = YEAR(GETDATE())
                  AND StareRetur != 'Anulat'";
            var dt = ExecuteQuery(sql);
            if (dt.Rows.Count == 0) return (0, 0);
            return (Convert.ToDecimal(dt.Rows[0][0]), Convert.ToInt32(dt.Rows[0][1]));
        }

        // ══════════════════════════════════════════════════════════════════
        // METODE NOI — Incasare Client (Crenganiș Andreea-Bianca)
        // ══════════════════════════════════════════════════════════════════

        // Returneaza suma deja incasata pentru o factura client (incasari existente)
        public decimal GetSumaIncasata(string serie, string numar)
        {
            string sql = @"
                SELECT ISNULL(SUM(SumaIncasata), 0)
                FROM Incasare
                WHERE SerieFact = @s AND NumarFact = @n";
            var result = ExecuteScalar(sql, new[] {
                new SqlParameter("@s", serie),
                new SqlParameter("@n", numar)
            });
            return Convert.ToDecimal(result);
        }

        // Returneaza urmatorul ID disponibil pentru Incasare
        public int GetNextIdIncasare()
        {
            string sql = "SELECT ISNULL(MAX(IdIncasare), 0) + 1 FROM Incasare";
            var result = ExecuteScalar(sql);
            return Convert.ToInt32(result);
        }

        // Salveaza o incasare noua (INSERT)
        public Incasare SaveIncasare(Incasare inc)
        {
            string sql = @"
                INSERT INTO Incasare (IdIncasare, DataIncasare, SumaIncasata, Canal, SerieFact, NumarFact)
                VALUES (@id, @data, @suma, @canal, @serie, @numar)";
            ExecuteNonQuery(sql, new[] {
                new SqlParameter("@id",    inc.IdIncasare),
                new SqlParameter("@data",  inc.DataIncasare),
                new SqlParameter("@suma",  inc.SumaIncasata),
                new SqlParameter("@canal", inc.Canal),
                new SqlParameter("@serie", inc.SerieFact),
                new SqlParameter("@numar", inc.NumarFact)
            });
            return inc;
        }

        // Salveaza un BonFiscal (INSERT) — document secundar pentru canal Numerar
        public BonFiscal SaveBonFiscal(BonFiscal bon)
        {
            string sql = @"
                INSERT INTO BonFiscal (DataEmitere, TotalValoare, IdCaserie, IdIncasare)
                VALUES (@data, @total, @caserie, @incasare)";
            ExecuteNonQuery(sql, new[] {
                new SqlParameter("@data",     bon.DataEmitere),
                new SqlParameter("@total",    bon.TotalValoare),
                new SqlParameter("@caserie",  bon.IdCaserie),
                new SqlParameter("@incasare", bon.IdIncasare)
            });
            return bon;
        }

        // Salveaza un ExtrasContIncasare (INSERT) — document secundar pentru canal ContBancar
        public ExtrasContIncasare SaveExtrasContIncasare(ExtrasContIncasare extras)
        {
            string sql = @"
                INSERT INTO ExtrasContIncasare (DataEmitere, SumaIncasata, IBAN, IdIncasare)
                VALUES (@data, @suma, @iban, @incasare)";
            ExecuteNonQuery(sql, new[] {
                new SqlParameter("@data",     extras.DataEmitere),
                new SqlParameter("@suma",     extras.SumaIncasata),
                new SqlParameter("@iban",     extras.IBAN),
                new SqlParameter("@incasare", extras.IdIncasare)
            });
            return extras;
        }

        // Actualizeaza starea de incasare a FacturiiClient dupa o noua incasare
        public void UpdateStareIncasareFactura(string serie, string numar,
                                                decimal sumaNoua, decimal restCurent)
        {
            // Daca restul devine 0 (sau mai mic) dupa aceasta incasare -> Achitat
            // Altfel -> PartialIncasat
            string stareNoua = (restCurent - sumaNoua) <= 0 ? "Achitat" : "PartialIncasat";
            string sql = @"
                UPDATE FacturaClient
                SET StareIncasare = @stare, DataOperare = GETDATE()
                WHERE Serie = @s AND Numar = @n";
            ExecuteNonQuery(sql, new[] {
                new SqlParameter("@stare", stareNoua),
                new SqlParameter("@s",     serie),
                new SqlParameter("@n",     numar)
            });
        }

        // Returneaza incasarile unui client (pentru grila din formular)
        public List<Incasare> FindIncasariByClient(int codClient)
        {
            string sql = @"
                SELECT i.IdIncasare, i.DataIncasare, i.SumaIncasata, i.Canal, i.SerieFact, i.NumarFact
                FROM Incasare i
                INNER JOIN FacturaClient fc ON i.SerieFact = fc.Serie AND i.NumarFact = fc.Numar
                WHERE fc.CodClient = @cod
                ORDER BY i.DataIncasare DESC";
            var dt = ExecuteQuery(sql, new[] { new SqlParameter("@cod", codClient) });
            var lista = new List<Incasare>();
            foreach (DataRow row in dt.Rows)
                lista.Add(MapIncasare(row));
            return lista;
        }

        // Totaluri luna curenta pentru incasari
        public (decimal total, int nr) GetTotaluriLunaIncasari()
        {
            string sql = @"
                SELECT ISNULL(SUM(SumaIncasata), 0), COUNT(*)
                FROM Incasare
                WHERE MONTH(DataIncasare) = MONTH(GETDATE())
                  AND YEAR(DataIncasare)  = YEAR(GETDATE())";
            var dt = ExecuteQuery(sql);
            if (dt.Rows.Count == 0) return (0, 0);
            return (Convert.ToDecimal(dt.Rows[0][0]), Convert.ToInt32(dt.Rows[0][1]));
        }

        // ══════════════════════════════════════════════════════════════════
        // MAPPERS — DataRow -> obiecte C#
        // ══════════════════════════════════════════════════════════════════

        private FacturaClient MapFacturaClient(DataRow row) => new FacturaClient
        {
            Serie          = row["Serie"].ToString(),
            Numar          = row["Numar"].ToString(),
            DataDocument   = Convert.ToDateTime(row["DataDocument"]),
            ValoareTotala  = Convert.ToDecimal(row["ValoareTotala"]),
            Scadenta       = row["Scadenta"] != DBNull.Value ? Convert.ToDateTime(row["Scadenta"]) : DateTime.MinValue,
            TVA            = row["TVA"] != DBNull.Value ? Convert.ToDecimal(row["TVA"]) : 0,
            StareIncasare  = row["StareIncasare"].ToString(),
            CodClient      = Convert.ToInt32(row["CodClient"])
        };

        private FacturaFurnizor MapFacturaFurnizor(DataRow row) => new FacturaFurnizor
        {
            Serie         = row["Serie"].ToString(),
            Numar         = row["Numar"].ToString(),
            DataDocument  = Convert.ToDateTime(row["DataDocument"]),
            ValoareTotala = Convert.ToDecimal(row["ValoareTotala"]),
            Scadenta      = row["Scadenta"] != DBNull.Value ? Convert.ToDateTime(row["Scadenta"]) : DateTime.MinValue,
            TVA           = row["TVA"] != DBNull.Value ? Convert.ToDecimal(row["TVA"]) : 0,
            CodFurnizor   = Convert.ToInt32(row["CodFurnizor"])
        };

        private FacturaRetur MapFacturaRetur(DataRow row) => new FacturaRetur
        {
            Serie          = row["Serie"].ToString(),
            Numar          = row["Numar"].ToString(),
            DataDocument   = Convert.ToDateTime(row["DataDocument"]),
            ValoareRetur   = Convert.ToDecimal(row["ValoareRetur"]),
            StareRetur     = row["StareRetur"].ToString(),
            TipRetur       = row["TipRetur"].ToString(),
            CodClient      = row["CodClient"] != DBNull.Value ? (int?)Convert.ToInt32(row["CodClient"]) : null,
            CodFurnizor    = row["CodFurnizor"] != DBNull.Value ? (int?)Convert.ToInt32(row["CodFurnizor"]) : null,
            SerieFactInit  = row["SerieFactInit"] != DBNull.Value ? row["SerieFactInit"].ToString() : null,
            NumarFactInit  = row["NumarFactInit"] != DBNull.Value ? row["NumarFactInit"].ToString() : null
        };

        private Incasare MapIncasare(DataRow row) => new Incasare
        {
            IdIncasare   = Convert.ToInt32(row["IdIncasare"]),
            DataIncasare = Convert.ToDateTime(row["DataIncasare"]),
            SumaIncasata = Convert.ToDecimal(row["SumaIncasata"]),
            Canal        = row["Canal"].ToString(),
            SerieFact    = row["SerieFact"].ToString(),
            NumarFact    = row["NumarFact"].ToString()
        };
    }
}
