namespace NatoHrmsBackend.Models
{
	// One value of the Activity master (dropdown)
	public class ActivityRow
	{
		public int ActivityId { get; set; }
		public string ActivityName { get; set; }
	}

	public class ActivityRequest
	{
		public string? Name { get; set; }
	}
}
