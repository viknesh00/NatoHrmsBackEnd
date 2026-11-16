namespace NatoHrmsBackend.Models
{
	// One value of the Activity master (dropdown)
	public class ActivityRow
	{
		public int ActivityId { get; set; }
		public string ActivityName { get; set; }
	}

	// One value of the Asset master (dropdown)
	public class AssetRow
	{
		public int AssetId { get; set; }
		public string AssetName { get; set; }
	}

	public class ActivityRequest
	{
		public string? Name { get; set; }
	}
}
