using AGVROSEmulator.AGVRos;
using Microsoft.AspNetCore.Mvc;

namespace AGVROSEmulator.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class PoseController : ControllerBase
    {
        /// <summary>讀取模擬車目前站號、座標與角度。</summary>
        [HttpGet]
        public ActionResult<AgvPose> Get()
        {
            AgvPose pose = Utility.AGVEmulator.GetPose();
            if (pose == null)
                return StatusCode(StatusCodes.Status503ServiceUnavailable, "模擬器尚未連上 rosbridge。");
            return Ok(pose);
        }

        /// <summary>把模擬車定位到指定站號與座標。</summary>
        [HttpPost]
        public ActionResult<AgvPose> Localize([FromBody] LocalizeAgvRequest request)
        {
            if (request == null)
                return BadRequest("缺少定位內容。");

            if (!Utility.AGVEmulator.TryLocalize(request.TagId, request.X, request.Y, request.Angle, out string error))
            {
                if (error != null && error.Contains("rosbridge"))
                    return StatusCode(StatusCodes.Status503ServiceUnavailable, error);
                return BadRequest(error);
            }

            return Ok(Utility.AGVEmulator.GetPose());
        }
    }

    public sealed class LocalizeAgvRequest
    {
        public int TagId { get; set; }

        public double X { get; set; }

        public double Y { get; set; }

        /// <summary>車頭角度，單位度。</summary>
        public double Angle { get; set; }
    }
}
