using System;

namespace LabelPrinterApp.Models
{
    public class MasterSerialItem
    {
        public int Id { get; set; }
        public int MasterItemId { get; set; }
        public string SerialNo { get; set; } = "";
        public string Psid { get; set; } = "";
        public bool IsPrinted { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
