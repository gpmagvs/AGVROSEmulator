using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace AGVROSEmulator.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class BatteryStateController : ControllerBase
    {


        [HttpPost("ErrorCode")]
        public async Task<IActionResult> SetErrorCode(byte errorCode)
        {
            Utility.AGVEmulator.moduleInfo.Battery.errorCode = errorCode;
            return Ok();
        }

        /// <summary>設定電量百分比，0 到 100。</summary>
        [HttpPost("Level")]
        public ActionResult SetLevel(byte level)
        {
            if (level > 100)
                return BadRequest("電量必須介於 0 到 100。");

            Utility.AGVEmulator.moduleInfo.Battery.batteryLevel = level;
            return Ok();
        }
    }
}
