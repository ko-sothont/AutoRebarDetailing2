using Autodesk.Revit.DB.Structure;
using CommunityToolkit.Mvvm.ComponentModel;

namespace AutoRebarDetailing.Models
{
    public partial class RebarItemModel : ObservableObject
    {
        public Rebar RevitRebar { get; }

        [ObservableProperty] private bool _isSelected = true;
        public string RebarNumber { get; }
        public string ShapeName { get; }

        public RebarItemModel(Rebar rebar)
        {
            RevitRebar = rebar;
            // Lấy Rebar Number (Số hiệu thép)
            RebarNumber = rebar.LookupParameter("Rebar Number")?.AsString() ?? rebar.LookupParameter("Mark")?.AsString() ?? "N/A";

            // Lấy tên hình dáng
            var shape = rebar.Document.GetElement(rebar.GetShapeId()) as RebarShape;
            ShapeName = shape?.Name ?? "Straight";
        }
    }
}