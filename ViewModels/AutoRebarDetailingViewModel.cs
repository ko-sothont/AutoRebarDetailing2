using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Structure;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using AutoRebarDetailing.Models;

namespace AutoRebarDetailing.ViewModels
{
    public partial class AutoRebarDetailingViewModel : ObservableObject
    {
        private Document _doc;
        private View _activeView;

        [ObservableProperty] private ObservableCollection<RebarItemModel> _rebars;
        [ObservableProperty] private bool _createTag = true;
        [ObservableProperty] private bool _selectAll = true;

        public string SummaryText => $"Sẽ rải: {Rebars?.Count(r => r.IsSelected) ?? 0} loại thép";

        // Action dùng để điều khiển đóng cửa sổ từ ViewModel
        public Action CloseAction { get; set; }
        public bool IsSubmitted { get; private set; } = false;

        // Constructor nhận thêm Document và View từ bên ngoài truyền vào
        public AutoRebarDetailingViewModel(Document doc, View activeView, List<RebarItemModel> uniqueRebars)
        {
            _doc = doc;
            _activeView = activeView;
            Rebars = new ObservableCollection<RebarItemModel>(uniqueRebars);

            foreach (var item in Rebars)
            {
                item.PropertyChanged += (s, e) => {
                    if (e.PropertyName == nameof(RebarItemModel.IsSelected))
                        OnPropertyChanged(nameof(SummaryText));
                };
            }
        }

        partial void OnSelectAllChanged(bool value)
        {
            foreach (var rebar in Rebars) rebar.IsSelected = value;
        }

        // Lệnh được gọi khi bấm nút PLACE DETAILS trên giao diện
        [RelayCommand]
        private void Submit()
        {
            IsSubmitted = true;
            CloseAction?.Invoke(); // Ra lệnh đóng cửa sổ
        }

        // TOÀN BỘ LOGIC VẼ THÉP NÂNG CẤP: Chỉ xử lý thép ĐANG HIỂN THỊ (Visible in View)
        public void GenerateDetails(XYZ startPoint)
        {
            var detailType = new FilteredElementCollector(_doc)
                .OfClass(typeof(RebarBendingDetailType))
                .Cast<RebarBendingDetailType>()
                .FirstOrDefault();

            if (detailType == null) return;

            ElementId textTypeId = _doc.GetDefaultElementTypeId(ElementTypeGroup.TextNoteType);

            using var t = new Transaction(_doc, "Auto Detailing Visible Only");
            t.Start();

            // ==============================================================================
            // CẤU HÌNH KHOẢNG HỞ
            double gapBetweenElementsMm = 250;
            double whitespaceAboveDetailMm = 40;
            // ==============================================================================

            double internalGap = UnitUtils.ConvertToInternalUnits(gapBetweenElementsMm, UnitTypeId.Millimeters);
            double internalWhitespace = UnitUtils.ConvertToInternalUnits(whitespaceAboveDetailMm, UnitTypeId.Millimeters);

            XYZ viewRight = _activeView.RightDirection;
            XYZ viewUp = _activeView.UpDirection;

            double nextAvailableLocalX = 0;
            int successCount = 0;
            List<string> errorLogs = new List<string>();

            foreach (var item in Rebars.Where(x => x.IsSelected))
            {
                try
                {
                    // ==============================================================================
                    // BƯỚC QUAN TRỌNG: KIỂM TRA HIỂN THỊ TRONG ACTIVE VIEW
                    // Nếu thanh thép đang bị ẩn (do Filter, Hide Elements, hoặc Category bị tắt) -> BỎ QUA LUÔN
                    if (item.RevitRebar.IsHidden(_activeView)) continue;

                    // Kiểm tra thêm xem Category Structural Rebar có đang bị tắt trong View không
                    Category rebarCat = item.RevitRebar.Category;
                    if (rebarCat != null && !_activeView.GetCategoryHidden(rebarCat.Id) == false) continue;
                    // ==============================================================================

                    // 1. DỰNG HÌNH NHÁP (GHOST) ĐỂ ĐO KÍCH THƯỚC
                    Element ghostDetail = null;
                    try
                    {
                        ghostDetail = RebarBendingDetail.Create(
                            _doc, _activeView.Id, item.RevitRebar.Id, 0, detailType, startPoint, 0.0);
                    }
                    catch
                    {
                        // Nếu Revit không hỗ trợ vẽ hình (thép 3D/FreeForm) -> Bỏ qua không vẽ gì cả 
                        // để đúng ý bạn là "chỉ lấy những gì nhìn thấy và vẽ được"
                        continue;
                    }

                    _doc.Regenerate();

                    double shapeWidth = 0;
                    double shapeHeight = 0;

                    if (ghostDetail != null)
                    {
                        BoundingBoxXYZ bbox = ghostDetail.get_BoundingBox(_activeView);
                        if (bbox != null)
                        {
                            shapeWidth = bbox.Max.X - bbox.Min.X;
                            shapeHeight = bbox.Max.Y - bbox.Min.Y;
                        }
                        _doc.Delete(ghostDetail.Id); // Xóa nháp
                    }

                    // Tọa độ đặt thật (Tịnh tiến theo hàng ngang)
                    double finalItemWidth = Math.Max(shapeWidth, UnitUtils.ConvertToInternalUnits(200, UnitTypeId.Millimeters));
                    double exactPlacementLocalX = nextAvailableLocalX + (finalItemWidth / 2.0);
                    XYZ exactPlacementWorld = startPoint + viewRight * exactPlacementLocalX;

                    // 2. VẼ HÌNH THẬT
                    RebarBendingDetail.Create(
                        _doc, _activeView.Id, item.RevitRebar.Id, 0, detailType, exactPlacementWorld, 0.0);

                    // 3. IN CHỮ D22(5)
                    if (CreateTag && textTypeId != ElementId.InvalidElementId)
                    {
                        try
                        {
                            string barTypeStr = "D??";
                            ElementId typeId = item.RevitRebar.GetTypeId();
                            if (typeId != ElementId.InvalidElementId)
                            {
                                RebarBarType rType = _doc.GetElement(typeId) as RebarBarType;
                                if (rType != null)
                                {
                                    Parameter diaParam = rType.get_Parameter(BuiltInParameter.REBAR_BAR_DIAMETER);
                                    if (diaParam != null)
                                    {
                                        double diaMm = UnitUtils.ConvertFromInternalUnits(diaParam.AsDouble(), UnitTypeId.Millimeters);
                                        barTypeStr = $"D{Math.Round(diaMm)}";
                                    }
                                }
                            }

                            string quantityStr = item.RevitRebar.Quantity.ToString();
                            string tagText = $"{barTypeStr}({quantityStr})";

                            XYZ textPoint = exactPlacementWorld + viewUp * ((shapeHeight / 2.0) + internalWhitespace);

                            TextNoteOptions options = new TextNoteOptions(textTypeId)
                            {
                                HorizontalAlignment = HorizontalTextAlignment.Center,
                                VerticalAlignment = VerticalTextAlignment.Bottom
                            };
                            TextNote.Create(_doc, _activeView.Id, textPoint, tagText, options);
                        }
                        catch { }
                    }

                    // 5. CẬP NHẬT TỌA ĐỘ CHO THANH TIẾP THEO
                    nextAvailableLocalX += finalItemWidth + internalGap;
                    successCount++;
                }
                catch (Exception ex)
                {
                    errorLogs.Add($"- Lỗi hệ thống thanh {item.RebarNumber}: {ex.Message}");
                }
            }

            t.Commit();

            if (successCount > 0)
            {
                Autodesk.Revit.UI.TaskDialog.Show("Thành công", $"Đã rải xong {successCount} loại thép đang hiển thị trong View.");
            }
        }
    }
}