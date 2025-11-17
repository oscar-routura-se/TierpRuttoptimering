using Application;

// Referens till ditt A_Application-projekt

namespace Userinterface
{
    class Program
    {
        static void Main(string[] args)
        {
            Console.WriteLine("Applikationen startar...");

            // Skapa en instans av din applikationsservice s
            var appService = new Pipeline();

            // Kör applikationen
            appService.Run();

            Console.WriteLine("Applikationen avslutades.");
        }
    }
}