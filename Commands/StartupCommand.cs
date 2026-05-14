using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Structure;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Selection;
using Nice3point.Revit.Toolkit.External;
using AutoRebarDetailing.Models;
using AutoRebarDetailing.ViewModels;
using AutoRebarDetailing.Views;

namespace AutoRebarDetailing.Commands
{
    [Transaction(TransactionMode.Manual)]
    public class StartupCommand : ExternalCommand
    {
        public override void Execute()
        {
            UIDocument uidoc = Application.ActiveUIDocument;
            Document doc = uidoc.Document;

            // 1. Pick Object (Phải gọi ngoài View)
            var refObj = uidoc.Selection.PickObject(ObjectType.Element, "Chọn Assembly hoặc thanh thép...");
            var elem = doc.GetElement(refObj);
            var assemblyId = elem is AssemblyInstance asm ? asm.Id : (elem as Rebar)?.AssemblyInstanceId;

            if (assemblyId == null || assemblyId == ElementId.InvalidElementId) return;

            // 2. Lấy danh sách thép
            // 2. Lấy danh sách thép
            var allRebars = new FilteredElementCollector(doc).OfClass(typeof(Rebar))
                .Cast<Rebar>().Where(r => r.AssemblyInstanceId == assemblyId)
                .Select(r => new RebarItemModel(r)).ToList();

            // ====================================================================
            // LOGIC NÂNG CẤP: Lọc thép theo TÊN + TỔNG CHIỀU DÀI + KÍCH THƯỚC CẠNH (A, B, C...)
            var rebars = allRebars.GroupBy(m =>
            {
                // 1. Khởi tạo chữ ký bằng Tên hình dáng (VD: Shape 21)
                string signature = m.ShapeName;

                // 2. Cộng thêm Tổng chiều dài vào chữ ký để tăng độ chính xác
                Parameter lenParam = m.RevitRebar.get_Parameter(BuiltInParameter.REBAR_ELEM_LENGTH);
                if (lenParam != null)
                {
                    double lenMm = Math.Round(UnitUtils.ConvertFromInternalUnits(lenParam.AsDouble(), UnitTypeId.Millimeters));
                    signature += $"_L{lenMm}";
                }

                // 3. Quét qua các tham số cạnh (A, B, C, D, E...) và cộng vào chữ ký
                string[] dimParams = { "A", "B", "C", "D", "E", "F", "G", "a", "b", "c", "d", "e", "f", "g" };
                foreach (string paramName in dimParams)
                {
                    Parameter p = m.RevitRebar.LookupParameter(paramName);
                    if (p != null && p.HasValue)
                    {
                        double valMm = Math.Round(UnitUtils.ConvertFromInternalUnits(p.AsDouble(), UnitTypeId.Millimeters));
                        if (valMm > 0)
                        {
                            signature += $"_{paramName}{valMm}";
                        }
                    }
                }

                // Kết quả chữ ký sẽ ra dạng như: "Shape 21_L1300_A400_B450_C450"
                return signature;
            })
            .Select(g => g.First())
            .OrderBy(m => m.ShapeName)
            .ToList();
            // ====================================================================

            if (!rebars.Any()) return;

            // 3. Khởi tạo ViewModel (Truyền Document vào để ViewModel tự xử lý)
            var vm = new AutoRebarDetailingViewModel(doc, uidoc.ActiveView, rebars);
            var view = new AutoRebarDetailingView(vm);

            // 4. Mở cửa sổ UI
            view.ShowDialog();

            // 5. Nếu User đã bấm nút PLACE DETAILS trong ViewModel
            if (vm.IsSubmitted)
            {
                // ====================================================================
                // FIX LỖI "NO WORK PLANE SET": Tự động tạo bảng vẽ Ảo cho Mặt Đứng/Mặt Cắt
                if (uidoc.ActiveView.SketchPlane == null)
                {
                    using (Transaction tPlane = new Transaction(doc, "Auto Set Work Plane"))
                    {
                        tPlane.Start();
                        // Tạo mặt phẳng vuông góc với hướng nhìn của View hiện tại
                        Plane plane = Plane.CreateByNormalAndOrigin(uidoc.ActiveView.ViewDirection, uidoc.ActiveView.Origin);
                        SketchPlane sketchPlane = SketchPlane.Create(doc, plane);

                        // Gán mặt phẳng này cho View
                        uidoc.ActiveView.SketchPlane = sketchPlane;
                        tPlane.Commit();
                    }
                }
                // ====================================================================

                // Chọn điểm (Bây giờ thì thoải mái click trên mọi loại View mà không sợ văng)
                XYZ p = uidoc.Selection.PickPoint("Chọn điểm rải");

                // Gọi ViewModel thực thi lệnh vẽ
                vm.GenerateDetails(p);
            }
        }
    }
}