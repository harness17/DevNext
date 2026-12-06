using AutoMapper;
using ClosedXML.Excel;
using DatabaseSample.Common;
using DatabaseSample.Data;
using DatabaseSample.Entity;
using DatabaseSample.Models;
using DatabaseSample.Repository;
using Dev.CommonLibrary.Common;
using Microsoft.Extensions.Logging.Abstractions;

namespace DatabaseSample.Service
{
    public class DatabaseSampleService
    {
        private readonly DatabaseSampleDbContext _context;
        private readonly SampleEntityRepository _sampleRepository;
        private readonly SampleEntityChildRepository _childRepository;
        private readonly IHttpContextAccessor _httpContextAccessor;

        public DatabaseSampleService(DatabaseSampleDbContext context, IHttpContextAccessor httpContextAccessor)
        {
            _context = context;
            // ポイント: Repository はサービス内で new して使う（DIせず）
            //           Repository 自体が DBContext に依存するため、DI 済みの context を渡して初期化する
            _sampleRepository = new SampleEntityRepository(context);
            _childRepository  = new SampleEntityChildRepository(context);
            _httpContextAccessor = httpContextAccessor;
        }

        public DatabaseSampleViewModel GetSampleEntityList(DatabaseSampleViewModel model)
        {
            if (model.Cond == null) model.Cond = new DatabaseSampleCondViewModel();
            // ページャー設定（件数・ページ番号・ソート列を CondViewModel に反映）
            LocalUtil.SetPager(model.Cond, model);
            model.RowData = _sampleRepository.GetSampleEntityList(
                _sampleRepository.GetCondModel(model.Cond));
            return model;
        }

        // ポイント: AutoMapper の設定は都度 new MapperConfiguration() で行うローカル設定パターン
        //           グローバル設定（Profile）の代わりに、メソッド内で用途に特化したマッピングを定義できる
        public void InsSampleEntity(DatabaseSampleDetailViewModel model, string? userName)
        {
            var mapper = new MapperConfiguration(cfg =>
                cfg.CreateMap<DatabaseSampleDetailViewModel, SampleEntity>()
                   // ポイント: ForMember でログインユーザー名を ApplicationUserId に割り当てる
                   .ForMember(d => d.ApplicationUserId, o => o.MapFrom(s => userName)),
                NullLoggerFactory.Instance).CreateMapper();

            SampleEntity entity = mapper.Map<SampleEntity>(model);
            // ポイント: SetForCreate() は EntityBase の拡張メソッド
            //           CreateDate / UpdateDate / DelFlag などの共通フィールドを初期値セットする
            entity.SetForCreate();
            _sampleRepository.Insert(entity);
        }

        public DatabaseSampleDetailViewModel? GetSampleEntity(int id)
        {
            var entity = _sampleRepository.SelectById((long)id);
            if (entity == null) return null;

            var mapper = new MapperConfiguration(cfg =>
                cfg.CreateMap<SampleEntity, DatabaseSampleDetailViewModel>(),
                NullLoggerFactory.Instance).CreateMapper();
            return mapper.Map<DatabaseSampleDetailViewModel>(entity);
        }

        public void UpdSampleEntity(DatabaseSampleDetailViewModel model, IWebHostEnvironment env)
        {
            var mapper = new MapperConfiguration(cfg =>
                cfg.CreateMap<DatabaseSampleDetailViewModel, SampleEntity>(),
                NullLoggerFactory.Instance).CreateMapper();

            // ポイント: DB から既存エンティティを取得してから Map することで
            //           ViewModel にないフィールド（CreateDate 等）を上書きせずに済む
            SampleEntity updEntity = _sampleRepository.SelectById(model.Id!)!;
            updEntity = mapper.Map(model, updEntity);

            var attachFilesName = new List<string>();
            if (model.FileData_file != null && model.FileData_file.Any(f => f != null))
            {
                var tempFolderPath = Path.Combine(env.WebRootPath, "Uploads", "Sample", model.Id?.ToString() ?? "0");
                Directory.CreateDirectory(tempFolderPath);

                foreach (var fileitem in model.FileData_file.Where(f => f != null))
                {
                    if (fileitem != null && Dev.CommonLibrary.Common.Util.IsSafePath(fileitem.FileName, true))
                    {
                        var fileName = Dev.CommonLibrary.Common.Util.SetFileName(fileitem.FileName);
                        var filePath = Path.Combine(tempFolderPath, fileName);
                        using (var stream = new FileStream(filePath, FileMode.Create))
                            fileitem.CopyTo(stream);
                        attachFilesName.Add(fileName);
                    }
                }
            }
            updEntity.FileData = string.Join(",", attachFilesName);
            _sampleRepository.Update(updEntity);
        }

        public void DelSampleEntity(int id)
        {
            // ポイント: 子エンティティを先に論理削除してから親を論理削除する
            _childRepository.LogicalDeleteByParentId(id);

            var entity = _context.SampleEntity.Find((long)id);
            if (entity != null) _sampleRepository.LogicalDelete(entity);
        }

        // ─────────────────────────────────────────────
        // 子エンティティ CRUD
        // ─────────────────────────────────────────────

        /// <summary>親エンティティの詳細（親情報 + 子一覧）を取得して返す</summary>
        public DatabaseSampleDetailsViewModel? GetParentDetails(long id)
        {
            var parent = _sampleRepository.SelectById(id);
            if (parent == null || parent.DelFlag) return null;

            return new DatabaseSampleDetailsViewModel
            {
                Parent   = parent,
                Children = _childRepository.GetChildrenByParentId(id)
            };
        }

        /// <summary>子エンティティを編集 ViewModel に変換して返す</summary>
        public DatabaseSampleChildEditViewModel? GetChildEditModel(long id)
        {
            var entity = _childRepository.SelectById(id);
            if (entity == null || entity.DelFlag) return null;

            var mapper = new MapperConfiguration(
                cfg => cfg.CreateMap<SampleEntityChild, DatabaseSampleChildEditViewModel>()
                          // ポイント: SumpleEntityID（FK）を ViewModel の ParentId にマッピングする
                          .ForMember(d => d.ParentId, o => o.MapFrom(s => s.SumpleEntityID)),
                NullLoggerFactory.Instance).CreateMapper();

            return mapper.Map<DatabaseSampleChildEditViewModel>(entity);
        }

        /// <summary>子エンティティを新規作成する</summary>
        public void InsChild(DatabaseSampleChildEditViewModel model)
        {
            var mapper = new MapperConfiguration(
                cfg => cfg.CreateMap<DatabaseSampleChildEditViewModel, SampleEntityChild>()
                          .ForMember(d => d.SumpleEntityID, o => o.MapFrom(s => s.ParentId)),
                NullLoggerFactory.Instance).CreateMapper();

            var entity = mapper.Map<SampleEntityChild>(model);
            _childRepository.Insert(entity);
        }

        /// <summary>子エンティティを更新する</summary>
        public void UpdChild(DatabaseSampleChildEditViewModel model)
        {
            var entity = _childRepository.SelectById(model.Id!)!;

            var mapper = new MapperConfiguration(
                cfg => cfg.CreateMap<DatabaseSampleChildEditViewModel, SampleEntityChild>()
                          .ForMember(d => d.SumpleEntityID, o => o.MapFrom(s => s.ParentId)),
                NullLoggerFactory.Instance).CreateMapper();

            entity = mapper.Map(model, entity);
            _childRepository.Update(entity);
        }

        /// <summary>子エンティティを論理削除する</summary>
        public void DelChild(long id)
        {
            var entity = _childRepository.SelectById(id);
            if (entity != null) _childRepository.LogicalDelete(entity);
        }

        // ─────────────────────────────────────────────
        // 一括登録・編集
        // ─────────────────────────────────────────────

        /// <summary>一括編集用 ViewModel を取得する（親エンティティ + 子一覧）</summary>
        public DatabaseSampleBulkEditViewModel? GetBulkEditModel(long id)
        {
            var parent = _sampleRepository.SelectById(id);
            if (parent == null || parent.DelFlag) return null;

            var mapper = new MapperConfiguration(
                cfg => cfg.CreateMap<SampleEntity, DatabaseSampleBulkEditViewModel>(),
                NullLoggerFactory.Instance).CreateMapper();

            var model = mapper.Map<DatabaseSampleBulkEditViewModel>(parent);

            model.Children = _childRepository.GetChildrenByParentId(id)
                .Select(c => new DatabaseSampleBulkChildViewModel
                {
                    Id         = c.Id,
                    StringData = c.StringData,
                    IntData    = c.IntData,
                    BoolData   = c.BoolData
                }).ToList();

            return model;
        }

        /// <summary>親エンティティと子エンティティをまとめて新規登録する</summary>
        public void BulkInsert(DatabaseSampleBulkEditViewModel model, string? userName)
        {
            var parentMapper = new MapperConfiguration(
                cfg => cfg.CreateMap<DatabaseSampleBulkEditViewModel, SampleEntity>()
                          .ForMember(d => d.ApplicationUserId, o => o.MapFrom(_ => userName)),
                NullLoggerFactory.Instance).CreateMapper();

            var parent = parentMapper.Map<SampleEntity>(model);
            _sampleRepository.Insert(parent);

            // ポイント: 親の INSERT 後に parent.Id が確定するので SumpleEntityID を設定する
            foreach (var child in model.Children)
            {
                var childEntity = new SampleEntityChild
                {
                    SumpleEntityID = parent.Id,
                    StringData     = child.StringData,
                    IntData        = child.IntData,
                    BoolData       = child.BoolData
                };
                _childRepository.Insert(childEntity);
            }
        }

        /// <summary>
        /// 親エンティティと子エンティティをまとめて更新する。
        /// フォームに残っている子は UPDATE または INSERT、フォームから消えた子は論理削除する。
        /// </summary>
        /// <returns>更新した場合 true。親が存在しない・論理削除済みの場合は何もせず false</returns>
        public bool BulkUpdate(DatabaseSampleBulkEditViewModel model)
        {
            // ポイント: 親 Id も hidden 値で改ざんされうる。SelectById は論理削除済みも返し、存在しなければ null なので、
            //           確認せずに使うと削除済みの親を復活させたり null 参照で落ちたりする
            if (model.Id == null) return false;
            var parent = _sampleRepository.SelectById(model.Id.Value);
            if (parent == null || parent.DelFlag) return false;

            var parentMapper = new MapperConfiguration(
                cfg => cfg.CreateMap<DatabaseSampleBulkEditViewModel, SampleEntity>(),
                NullLoggerFactory.Instance).CreateMapper();

            parent = parentMapper.Map(model, parent);
            _sampleRepository.Update(parent);

            // ポイント: 更新対象は「この親の有効な子」に限定する。送信された Id を SelectById で直接引くと、
            //           改ざんした Id で別の親の子を書き換えられ、存在しない Id では null 参照で落ちるため
            var existingChildren = _childRepository.GetChildrenByParentId(model.Id!.Value)
                .ToDictionary(c => c.Id);
            var submittedIds = model.Children
                .Where(c => c.Id != null)
                .Select(c => c.Id!.Value)
                .ToHashSet();

            // フォームから消えた既存子を論理削除
            foreach (var existing in existingChildren.Values.Where(e => !submittedIds.Contains(e.Id)))
                _childRepository.LogicalDelete(existing);

            foreach (var child in model.Children)
            {
                if (child.Id != null)
                {
                    // Id あり → この親の既存の子だけを更新し、それ以外の Id（他の親の子・存在しない Id）は無視する
                    if (!existingChildren.TryGetValue(child.Id.Value, out var entity)) continue;
                    entity.StringData = child.StringData;
                    entity.IntData    = child.IntData;
                    entity.BoolData   = child.BoolData;
                    _childRepository.Update(entity);
                }
                else
                {
                    // Id なし → 新規行として INSERT
                    var entity = new SampleEntityChild
                    {
                        SumpleEntityID = model.Id!.Value,
                        StringData     = child.StringData,
                        IntData        = child.IntData,
                        BoolData       = child.BoolData
                    };
                    _childRepository.Insert(entity);
                }
            }

            return true;
        }

        // ─────────────────────────────────────────────
        // インポート
        // ─────────────────────────────────────────────

        public void InsertFile(ref DatabaseSampleImportViewModel model)
        {
            if (model.ImportDataFile != null)
                model.ImportErrList = ImportXlsxSample(model.ImportDataFile.OpenReadStream());
        }

        // ポイント: ClosedXML を使用した Excel ファイルのインポート処理
        private List<string> ImportXlsxSample(Stream fileStream)
        {
            var returnlist = new List<string>();

            using (var workbook = new XLWorkbook(fileStream))
            {
                var worksheet = workbook.Worksheets.First();
                var lastRow   = worksheet.LastRowUsed()?.RowNumber() ?? 0;
                if (lastRow < 2) return returnlist;

                var entityList = new List<SampleEntity>();

                for (int row = 2; row <= lastRow; row++)
                {
                    int col        = 3;
                    var tempEntity = new SampleEntity();
                    tempEntity.StringData = worksheet.Cell(row, col).GetValue<string>()?.Trim() ?? "";
                    col++;
                    // ポイント: 読み取った値は必ずエンティティへ代入する（以前は代入漏れで常に 0 / false になっていた）。
                    //           空セル・解釈できない値は既定値（0 / false）のまま取り込む
                    if (!worksheet.Cell(row, col).IsEmpty()
                        && int.TryParse(worksheet.Cell(row, col).GetValue<string>(), out int intData))
                        tempEntity.IntData = intData;
                    col++;
                    if (!worksheet.Cell(row, col).IsEmpty()
                        && bool.TryParse(worksheet.Cell(row, col).GetValue<string>(), out bool boolData))
                        tempEntity.BoolData = boolData;
                    col++;
                    Enum.TryParse(worksheet.Cell(row, col).GetValue<string>(), out SampleEnum sampleEnum);
                    tempEntity.EnumData = sampleEnum;
                    col++;
                    Enum.TryParse(worksheet.Cell(row, col).GetValue<string>(), out SampleEnum2 sampleEnum2);
                    tempEntity.EnumData2 = sampleEnum2;
                    tempEntity.SetForCreate();
                    entityList.Add(tempEntity);
                }

                if (returnlist.Count == 0)
                    _sampleRepository.BatchInsert(entityList);
            }

            return returnlist;
        }

        // ─────────────────────────────────────────────
        // エクスポート（Excel / PDF）
        // ─────────────────────────────────────────────

        // ポイント: ClosedXML を使用した Excel エクスポート
        public MemoryStream ExportFile(DatabaseSampleViewModel model, IWebHostEnvironment env)
        {
            var rowData      = _sampleRepository.GetBaseQuery(_sampleRepository.GetCondModel(model.Cond)).ToList();
            var templatePath = Path.Combine(env.WebRootPath, "Templates", "Excel", "SampleEntityTemplate.xlsx");
            var memorystream = new MemoryStream();

            XLWorkbook workbook;
            if (File.Exists(templatePath))
                workbook = new XLWorkbook(templatePath);
            else
                workbook = new XLWorkbook();

            using (workbook)
            {
                var ws       = workbook.Worksheets.FirstOrDefault() ?? workbook.Worksheets.Add("Sheet1");
                int intBaseRow = 2;
                foreach (var row in rowData)
                {
                    int intCol = 1;
                    ws.Cell(intBaseRow, intCol++).Value = row.Id;
                    ws.Cell(intBaseRow, intCol++).Value = row.ApplicationUserId;
                    ws.Cell(intBaseRow, intCol++).Value = row.StringData;
                    ws.Cell(intBaseRow, intCol++).Value = row.IntData;
                    ws.Cell(intBaseRow, intCol++).Value = row.BoolData;
                    ws.Cell(intBaseRow, intCol++).Value = row.EnumData.ToString();
                    ws.Cell(intBaseRow, intCol++).Value = row.EnumData2.ToString();
                    intBaseRow++;
                }
                workbook.SaveAs(memorystream);
                memorystream.Position = 0;
            }

            return memorystream;
        }

        // ポイント: PDF 出力は Playwright 印刷用 View に渡すデータだけをサービスで組み立てる
        public DatabaseSamplePdfListViewModel GetPdfList(DatabaseSampleViewModel model)
        {
            return new DatabaseSamplePdfListViewModel
            {
                OutputDate = DateTime.Now,
                Rows = _sampleRepository.GetBaseQuery(_sampleRepository.GetCondModel(model.Cond)).ToList()
            };
        }

        /// <summary>単体データのPDF印刷用データを取得する</summary>
        public DatabaseSamplePdfDetailViewModel? GetPdfDetail(int id, IWebHostEnvironment env)
        {
            var entity = _sampleRepository.SelectById((long)id);
            if (entity == null) return null;

            var imageExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".png", ".jpeg", ".jpg" };
            var uploadFolder = Path.Combine(env.WebRootPath, "Uploads", "Sample", entity.Id.ToString());
            var fileNames = (entity.FileData ?? "")
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

            var model = new DatabaseSamplePdfDetailViewModel
            {
                OutputDate = DateTime.Now,
                Parent = entity,
                Children = _childRepository.GetChildrenByParentId((long)id),
                NonImageFiles = fileNames
                    .Where(f => !imageExtensions.Contains(Path.GetExtension(f)))
                    .ToList()
            };

            foreach (var fileName in fileNames.Where(f => imageExtensions.Contains(Path.GetExtension(f))))
            {
                var filePath = Path.Combine(uploadFolder, fileName);
                if (!File.Exists(filePath)) continue;

                model.Images.Add(new DatabaseSamplePdfImageViewModel
                {
                    FileName = fileName,
                    DataUri = CreateDataUri(filePath)
                });
            }

            return model;
        }

        private static string CreateDataUri(string filePath)
        {
            var extension = Path.GetExtension(filePath).ToLowerInvariant();
            var mimeType = extension switch
            {
                ".jpg" or ".jpeg" => "image/jpeg",
                ".png" => "image/png",
                _ => "application/octet-stream"
            };
            return $"data:{mimeType};base64,{Convert.ToBase64String(File.ReadAllBytes(filePath))}";
        }

        // ポイント: AutoMapper の前付け名・後付け名マッピングのサンプル
        public DatabaseMapperUsageSampleViewModel GetMapperUsage()
        {
            var model = new DatabaseMapperUsageSampleViewModel();
            var mapperConfig = new MapperConfiguration(cfg =>
            {
                cfg.RecognizeDestinationPrefixes("MapperUsage");
                cfg.RecognizeDestinationPostfixes("WithMapper");
                cfg.CreateMap<SampleEntity, DatabaseMapperUsageSampleDataModel>()
                   .ForMember(dest => dest.LastUpdatedBy, opt => opt.MapFrom(src => src.UpdateApplicationUserId))
                   .ForMember(dest => dest.LastUpdated,   opt => opt.MapFrom(src => src.UpdateDate));
            }, NullLoggerFactory.Instance);

            model.Data = _sampleRepository
                .GetQueryAs<DatabaseMapperUsageSampleDataModel>(config: mapperConfig)
                .ToList();
            return model;
        }
    }
}
