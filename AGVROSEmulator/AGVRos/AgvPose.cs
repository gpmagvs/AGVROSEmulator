namespace AGVROSEmulator.AGVRos
{
    /// <summary>模擬車目前對外的位置。</summary>
    public sealed class AgvPose
    {
        public int TagId { get; set; }

        public double X { get; set; }

        public double Y { get; set; }

        /// <summary>車頭角度，單位度。</summary>
        public double Angle { get; set; }

        public bool Running { get; set; }

        public byte BatteryLevel { get; set; }
    }
}
