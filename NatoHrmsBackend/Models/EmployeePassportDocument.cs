namespace NatoHrmsBackend.Models
{
	public class EmployeePassportDocument
	{
		public int SubmissionId { get; set; }
		public string FileName { get; set; } = "";
		public string ContentType { get; set; } = "application/octet-stream";
		public byte[] FileData { get; set; } = Array.Empty<byte>();
	}
}
