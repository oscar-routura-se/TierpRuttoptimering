using A_Application;

// Referens till ditt A_Application-projekt

namespace A_Userinterface
{
    class Program
    {
        static void Main(string[] args)
        {
            Console.WriteLine("dataprep-applikationen startar...");

            // Skapa en instans av din applikationsservice s
            var appService = new Pipeline();

            // Kör applikationen
            appService.Run();

            Console.WriteLine("dataprep-applikationen avslutades.");
        }
    }
}