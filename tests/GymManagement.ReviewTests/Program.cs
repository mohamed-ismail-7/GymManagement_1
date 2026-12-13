using System.Text.Json;

var root = new DirectoryInfo(AppContext.BaseDirectory);
while (root is not null && !File.Exists(Path.Combine(root.FullName, "GymManagementPL", "wwwroot", "images", "logo.jpg")))
    root = root.Parent;
if (root is null) throw new DirectoryNotFoundException("Run the tests from a checkout of GymManagement.");
ReviewTests.ValidJpeg = File.ReadAllBytes(Path.Combine(root.FullName, "GymManagementPL", "wwwroot", "images", "logo.jpg"));
var result = await ReviewTests.Run();
Console.WriteLine(result);
using var document = JsonDocument.Parse(result);
return document.RootElement.GetProperty("Failed").GetArrayLength() == 0 ? 0 : 1;
