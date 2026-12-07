using System;

namespace LabelPrinterApp.Models
{
    public class MasterItem
    {
        public int Id { get; set; }
        public string ModelName { get; set; } = "";
        public string Type { get; set; } = "";
        public string MakeCountry { get; set; } = "";
        public string Website { get; set; } = "";
        public string Company { get; set; } = "";
        public string Pn { get; set; } = "";
        public string Firmware { get; set; } = "";
        public string Rated { get; set; } = "";
        public string Warranty { get; set; } = "";
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
