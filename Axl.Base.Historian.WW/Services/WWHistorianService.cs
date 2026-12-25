using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Axl.Base.Historian.WW.Data;
using Axl.Base.Historian.WW.Interfaces;
using Axl.Base.Historian.WW.Models;
using Axl.Base.Interfaces;
using Axl.Base.Models;

namespace Axl.Base.Historian.WW.Services
{
    /// <summary>
    /// Service for querying live and historical Wonderware / AVEVA Historian data.
    /// Supports direct execution via secured <see cref="MsSqlEngine"/> as well as legacy <see cref="ISql"/> providers.
    /// </summary>
    public class WWHistorianService : IWWHistorian
    {
        private readonly ISql _legacyDb;
        private readonly MsSqlEngine _engine;
        private readonly int _chunkSize;

        /// <summary>
        /// Initializes a new instance using the secured <see cref="MsSqlEngine"/>.
        /// </summary>
        public WWHistorianService(MsSqlEngine engine, int chunkSize = 100)
        {
            _engine = engine ?? throw new ArgumentNullException(nameof(engine));
            _chunkSize = chunkSize;
        }

        /// <summary>
        /// Initializes a new instance using a connection string directly.
        /// </summary>
        public WWHistorianService(string connectionString, ILog log = null, int chunkSize = 100)
            : this(new MsSqlEngine(connectionString, log), chunkSize)
        {
        }

        /// <summary>
        /// Legacy constructor for existing codebases passing <see cref="ISql"/>.
        /// </summary>
        public WWHistorianService(ISql db, int chunkSize = 100)
        {
            _legacyDb = db ?? throw new ArgumentNullException(nameof(db));
            _chunkSize = chunkSize;
        }

        public async Task<Result<List<ValTag>>> GetLiveValuesAsync(IEnumerable<string> tagPaths, System.Threading.CancellationToken cancellationToken = default)
        {
            if (tagPaths == null || !tagPaths.Any())
                return Result<List<ValTag>>.Success(new List<ValTag>());

            var allResults = new List<ValTag>();
            var tagsList = tagPaths.ToList();

            for (int i = 0; i < tagsList.Count; i += _chunkSize)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var chunk = tagsList.Skip(i).Take(_chunkSize).ToList();
                var formattedTags = string.Join(",", chunk.Select(t => $"'{t.Replace("'", "''")}'"));

                var sql = $@"
                    SELECT 
                        Tag = v_AnalogLive.TagName, 
                        Actualizacion = DateTime, 
                        Valor = Value, 
                        Unit = ISNULL(Cast(EngineeringUnit.Unit as VarChar(20)),'N/A'), 
                        Quality, 
                        QualityDetail = v_AnalogLive.QualityDetail 
                    FROM v_AnalogLive 
                    LEFT JOIN AnalogTag ON AnalogTag.TagName = v_AnalogLive.TagName 
                    LEFT JOIN EngineeringUnit ON AnalogTag.EUKey = EngineeringUnit.EUKey 
                    WHERE v_AnalogLive.TagName IN ({formattedTags})";

                Result<List<ValTag>> result;
                if (_engine != null)
                {
                    result = _engine.ExecuteQuery(sql, r => new ValTag
                    {
                        Tag = r.IsDBNull(r.GetOrdinal("Tag")) ? string.Empty : r.GetString(r.GetOrdinal("Tag")),
                        Actualizacion = r.IsDBNull(r.GetOrdinal("Actualizacion")) ? DateTime.MinValue : r.GetDateTime(r.GetOrdinal("Actualizacion")),
                        Valor = r.IsDBNull(r.GetOrdinal("Valor")) ? (double?)null : Convert.ToDouble(r.GetValue(r.GetOrdinal("Valor"))),
                        Unit = r.IsDBNull(r.GetOrdinal("Unit")) ? "N/A" : r.GetString(r.GetOrdinal("Unit")),
                        Quality = r.IsDBNull(r.GetOrdinal("Quality")) ? 0 : Convert.ToInt32(r.GetValue(r.GetOrdinal("Quality"))),
                        QualityDetail = r.IsDBNull(r.GetOrdinal("QualityDetail")) ? 0 : Convert.ToInt32(r.GetValue(r.GetOrdinal("QualityDetail")))
                    });
                }
                else
                {
                    result = await _legacyDb.GetList<ValTag>(sql);
                }

                if (!result.IsSuccess) return Result<List<ValTag>>.Failure(result.Error);
                
                if (result.Value != null)
                    allResults.AddRange(result.Value);
            }

            return Result<List<ValTag>>.Success(allResults);
        }

        public async Task<Result<List<ValTag>>> GetHistoricalValuesAsync(IEnumerable<string> tagNames, DateTime start, DateTime end, int cycleCount = 1, System.Threading.CancellationToken cancellationToken = default)
        {
            if (tagNames == null || !tagNames.Any())
                return Result<List<ValTag>>.Success(new List<ValTag>());

            var allResults = new List<ValTag>();
            var tagsList = tagNames.ToList();

            for (int i = 0; i < tagsList.Count; i += _chunkSize)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var chunk = tagsList.Skip(i).Take(_chunkSize).ToList();
                var formattedTags = string.Join(",", chunk.Select(t => $"'{t.Replace("'", "''")}'"));

                var sql = $@"
                    SELECT 
                        Tag = temp.TagName, 
                        Actualizacion = DateTime, 
                        Valor = Value, 
                        Unit = ISNULL(Cast(EngineeringUnit.Unit as VarChar(20)),'N/A'), 
                        Quality, 
                        QualityDetail = temp.QualityDetail 
                    FROM ( 
                        SELECT * FROM History 
                        WHERE History.TagName IN ({formattedTags}) 
                        AND wwRetrievalMode = 'Cyclic' 
                        AND wwCycleCount = {cycleCount} 
                        AND wwQualityRule = 'Extended' 
                        AND wwVersion = 'Latest' 
                        AND DateTime >= @start 
                        AND DateTime <= @end
                    ) temp 
                    LEFT JOIN AnalogTag ON AnalogTag.TagName = temp.TagName 
                    LEFT JOIN EngineeringUnit ON AnalogTag.EUKey = EngineeringUnit.EUKey 
                    WHERE temp.StartDateTime >= @start 
                    ORDER BY Actualizacion DESC";

                Result<List<ValTag>> result;
                if (_engine != null)
                {
                    var parameters = new Dictionary<string, object>
                    {
                        { "@start", start },
                        { "@end", end }
                    };

                    result = _engine.ExecuteQuery(sql, r => new ValTag
                    {
                        Tag = r.IsDBNull(r.GetOrdinal("Tag")) ? string.Empty : r.GetString(r.GetOrdinal("Tag")),
                        Actualizacion = r.IsDBNull(r.GetOrdinal("Actualizacion")) ? DateTime.MinValue : r.GetDateTime(r.GetOrdinal("Actualizacion")),
                        Valor = r.IsDBNull(r.GetOrdinal("Valor")) ? (double?)null : Convert.ToDouble(r.GetValue(r.GetOrdinal("Valor"))),
                        Unit = r.IsDBNull(r.GetOrdinal("Unit")) ? "N/A" : r.GetString(r.GetOrdinal("Unit")),
                        Quality = r.IsDBNull(r.GetOrdinal("Quality")) ? 0 : Convert.ToInt32(r.GetValue(r.GetOrdinal("Quality"))),
                        QualityDetail = r.IsDBNull(r.GetOrdinal("QualityDetail")) ? 0 : Convert.ToInt32(r.GetValue(r.GetOrdinal("QualityDetail")))
                    }, parameters);
                }
                else
                {
                    var parameters = new { start, end };
                    result = await _legacyDb.GetList<ValTag>(sql, parameters);
                }

                if (!result.IsSuccess) return Result<List<ValTag>>.Failure(result.Error);

                if (result.Value != null)
                    allResults.AddRange(result.Value);
            }

            return Result<List<ValTag>>.Success(allResults);
        }

        public async Task<Result<List<WWResponse>>> GetHealthStatusAsync(bool onlyErrors = true, System.Threading.CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var sqlFinal = @"
                SELECT 
                    Tag = TagName, 
                    TagKey = wwTagKey, 
                    Mode = wwRetrievalMode, 
                    TimeDB = wwTimeDeadband, 
                    ValueDB = wwValueDeadband, 
                    TimeZone = wwTimeZone, 
                    Parameter = wwParameters, 
                    Selector = wwValueSelector 
                FROM v_Live";
            
            if (onlyErrors) sqlFinal += " WHERE Quality <> 192";

            if (_engine != null)
            {
                return _engine.ExecuteQuery(sqlFinal, r => new WWResponse
                {
                    Tag = r.IsDBNull(r.GetOrdinal("Tag")) ? null : r.GetValue(r.GetOrdinal("Tag")).ToString(),
                    TagKey = r.IsDBNull(r.GetOrdinal("TagKey")) ? null : r.GetValue(r.GetOrdinal("TagKey")).ToString(),
                    Mode = r.IsDBNull(r.GetOrdinal("Mode")) ? null : r.GetValue(r.GetOrdinal("Mode")).ToString(),
                    TimeDB = r.IsDBNull(r.GetOrdinal("TimeDB")) ? null : r.GetValue(r.GetOrdinal("TimeDB")).ToString(),
                    ValueDB = r.IsDBNull(r.GetOrdinal("ValueDB")) ? null : r.GetValue(r.GetOrdinal("ValueDB")).ToString(),
                    TimeZone = r.IsDBNull(r.GetOrdinal("TimeZone")) ? null : r.GetValue(r.GetOrdinal("TimeZone")).ToString(),
                    Parameter = r.IsDBNull(r.GetOrdinal("Parameter")) ? null : r.GetValue(r.GetOrdinal("Parameter")).ToString(),
                    Selector = r.IsDBNull(r.GetOrdinal("Selector")) ? null : r.GetValue(r.GetOrdinal("Selector")).ToString()
                });
            }

            return await _legacyDb.GetList<WWResponse>(sqlFinal);
        }

        public async Task<Result<List<SupTag>>> UpdateTagsDataAsync(List<SupTag> tags, bool useHistorical = false, int minutesBack = 5, System.Threading.CancellationToken cancellationToken = default)
        {
            if (tags == null || !tags.Any()) return Result<List<SupTag>>.Success(tags);

            var tagNames = tags.Select(t => t.Tag).Where(t => !string.IsNullOrEmpty(t)).Distinct();
            Result<List<ValTag>> result;

            if (useHistorical)
            {
                var end = DateTime.Now;
                var start = end.AddMinutes(-minutesBack);
                result = await GetHistoricalValuesAsync(tagNames, start, end, cancellationToken: cancellationToken);
            }
            else
            {
                result = await GetLiveValuesAsync(tagNames, cancellationToken: cancellationToken);
            }

            if (!result.IsSuccess) return Result<List<SupTag>>.Failure(result.Error);

            var data = result.Value ?? new List<ValTag>();
            foreach (var tag in tags)
            {
                tag.Resultado = data.FirstOrDefault(d => d.Tag == tag.Tag);
            }

            return Result<List<SupTag>>.Success(tags);
        }
    }
}
