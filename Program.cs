namespace LabTrack;

internal static class Program
{
    private static void Main()
    {
        Console.Title = "LabTrack";

        var data = new LabTrackData();
        data.SaveFailed += (s, message) => Console.WriteLine("Could not save the data file: " + message);

        data.LoadData();
        if (data.LoadProblem != null)
        {
            Console.WriteLine(data.LoadProblem);
            Input.Pause();
        }

        new MainMenu(data).Run();

        data.SaveData();
        Console.WriteLine("Data saved. Goodbye!");
    }
}
