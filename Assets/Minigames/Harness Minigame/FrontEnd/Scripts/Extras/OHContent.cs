using UnityEngine;

// All the open-house text in one place, so the team can edit wording without touching game code.
//  - Level 1 questions: for visitors who have never learned cloud computing.
//    Format: question, 3 short options, correct answer, HINT (shown after a wrong try),
//    and a 1-sentence WHY (shown after the right answer).
//  - "Did you know?" facts: shown at the end of every minigame.
//  - SIT courses for the Winner Room, company billboards, controls help.
// Please double-check NYP course names / descriptions against nyp.edu.sg before Open House.
public static class OHContent
{
    // ------------------------------------------------------------------ Level 1 questions
    [System.Serializable]
    public class Question
    {
        public string prompt;
        public string[] options;
        public int correct;
        public string hint;     // shown after a wrong answer - points at the idea, doesn't give it away
        public string why;      // one sentence after the right answer

        public Question(string prompt, string[] options, int correct, string hint, string why)
        { this.prompt = prompt; this.options = options; this.correct = correct; this.hint = hint; this.why = why; }
    }

    // File Transfer: one question per stop on the upload journey
    public static readonly Question[] UploadQuestions =
    {
        new Question("You save a photo \"to the cloud\". Where does it really go?",
            new[] { "Onto a computer in a data centre", "Up into the sky", "Nowhere - it stays only on your phone" }, 0,
            "The cloud isn't weather. It's other computers you reach over the internet.",
            "\"The cloud\" is just big computers (servers) in data centres that you use over the internet."),

        new Question("What does your file need to travel from your device to the cloud?",
            new[] { "A printer", "An internet connection", "A USB cable to the data centre" }, 1,
            "Think about what stops working when your Wi-Fi is off.",
            "Files travel to the cloud over the internet - through Wi-Fi, cables and routers."),

        new Question("What is a server?",
            new[] { "A waiter in a restaurant", "A type of Wi-Fi password", "A powerful computer that stores files and runs apps for others" }, 2,
            "It's a machine in the data centre you just saw - it 'serves' files to other devices.",
            "A server is a computer that stores data and runs services for other devices."),

        new Question("Why can you open your cloud file on a different phone or laptop?",
            new[] { "It's stored online, so any device you sign in on can download it", "Files copy themselves to every phone", "Your phone emails it to everyone" }, 0,
            "Where does the file live now - on your old phone, or online?",
            "Your file lives in the cloud, so you can download it on any device by signing in."),
    };

    // File Transfer: a pool per stop (the original question + new ones); each play picks one per stop at random
    public static readonly Question[][] UploadQuestionPools =
    {
        new[] {   // 1. Upload Screen
            UploadQuestions[0],
            new Question("Your video is too big to send in one go. What does your device do?",
                new[] { "Splits it into small pieces called packets", "Deletes half of it", "Prints it out" }, 0,
                "Read the info card above - it says what happens to your file.",
                "Big files are split into packets that travel separately and are joined back together at the end."),
            new Question("Which of these is UPLOADING?",
                new[] { "Watching a video someone else posted", "Sending a video from your phone to the cloud", "Turning your phone off" }, 1,
                "Up-loading: your file goes UP from your device.",
                "Uploading sends a file from your device to a server. Downloading brings a file back to you."),
        },
        new[] {   // 2. Network
            UploadQuestions[1],
            new Question("What does a router do?",
                new[] { "Stores all your photos", "Makes your screen brighter", "Sends data along a path towards where it needs to go" }, 2,
                "It 'routes' data - a bit like a GPS for packets.",
                "Routers pass packets from network to network until they reach the right server."),
            new Question("Your upload is really slow. What's the most likely reason?",
                new[] { "A weak or busy internet connection", "The video is the wrong colour", "The cloud is full of rain" }, 0,
                "What does your file travel through to get to the cloud?",
                "Upload speed depends on your connection - weak Wi-Fi or a busy network slows it down."),
        },
        new[] {   // 3. Server
            UploadQuestions[2],
            new Question("Where are lots of servers kept together?",
                new[] { "In a library", "In a data centre", "In your pencil case" }, 1,
                "It's a whole building full of servers, like the one at this stop.",
                "Data centres are buildings full of servers, with backup power, cooling and security."),
            new Question("Why does your cloud account need a password?",
                new[] { "To make your files bigger", "Servers don't need security", "So only you can get into your files" }, 2,
                "Who should be able to see your photos?",
                "Passwords and other security keep other people out of your files."),
        },
        new[] {   // 4. Cloud
            UploadQuestions[3],
            new Question("Your phone falls into the sea. What happens to the photos you saved to the cloud?",
                new[] { "They're still safe online - sign in on a new phone to get them", "They're gone forever", "They turn into fish" }, 0,
                "Where do those photos live - on the phone, or on servers?",
                "Cloud files live on servers, so losing your device doesn't mean losing your files."),
        },
    };

    // Wire game: the final question is picked at random from these (and not the same one twice in a row)
    public static readonly Question[] WireQuestions =
    {
        new Question("A cable comes loose between two servers. What happens?",
            new[] { "Nothing at all", "Data can't travel between them until it's reconnected", "The servers get faster" }, 1,
            "Data needs a path to travel on.",
            "Servers talk through network connections - no connection, no data."),
        new Question("What does a network switch do?",
            new[] { "Switches the lights on and off", "Charges phones", "Connects devices so they can send data to each other" }, 2,
            "It sits in the middle and links lots of cables together.",
            "A switch connects the computers and servers on a network so data reaches the right one."),
        new Question("Why does a server rack have a BACKUP power supply?",
            new[] { "To keep the servers running if the main power fails", "To make the servers faster", "Just for decoration" }, 0,
            "What happens to a computer when the power suddenly goes out?",
            "Backup power keeps servers online during a power cut, so websites and apps don't go down."),
        new Question("Which cable carries internet data around a data centre?",
            new[] { "A headphone cable", "A network cable (Ethernet or fibre-optic)", "A garden hose" }, 1,
            "It's the kind of cable you plug into a router.",
            "Network cables - copper Ethernet or glass fibre-optic - carry data between servers and the internet."),
        new Question("Why are the cables colour-coded in a server room?",
            new[] { "So technicians can quickly see which cable goes where", "Colours make data travel faster", "It's only to look nice" }, 0,
            "Think about what you used the colours for just now.",
            "Colour coding lets technicians trace and fix connections quickly."),
        new Question("What does it mean when people say \"the server is down\"?",
            new[] { "The server fell on the floor", "The server is downloading something", "It isn't working, so its website or app can't be reached" }, 2,
            "Remember the booth page that wouldn't load?",
            "'Down' means offline - nobody can reach what that server runs until it's fixed."),
        new Question("Fibre-optic cables send data using...",
            new[] { "Light", "Water", "Sound" }, 0,
            "They're made of very thin strands of glass.",
            "Fibre-optic cables send data as flashes of light, which makes them very fast."),
        new Question("Why do data centres keep their servers cool?",
            new[] { "So staff can wear jackets", "Busy servers get hot and can slow down or break if they overheat", "Cold air makes Wi-Fi stronger" }, 1,
            "Your laptop gets warm when it works hard.",
            "Thousands of busy servers make a lot of heat, so data centres use cooling to keep them running."),
    };

    static int lastWire = -1;
    public static Question RandomWireQuestion()
    {
        int i = Random.Range(0, WireQuestions.Length);
        if (WireQuestions.Length > 1 && i == lastWire) i = (i + 1 + Random.Range(0, WireQuestions.Length - 1)) % WireQuestions.Length;
        lastWire = i;
        return WireQuestions[i];
    }

    // one random question per File Transfer stop
    public static Question[] PickUploadQuestions()
    {
        var q = new Question[UploadQuestionPools.Length];
        for (int s = 0; s < q.Length; s++) q[s] = UploadQuestionPools[s][Random.Range(0, UploadQuestionPools[s].Length)];
        return q;
    }

    // Extra Level 1 questions other minigames can reuse (same format)
    public static readonly Question[] MoreLevel1Questions =
    {
        new Question("Which of these is a cloud service you may already use?",
            new[] { "A paper notebook", "Google Drive / iCloud photo backup", "A calculator" }, 1,
            "Think of an app that keeps your files safe online.",
            "Photo backups and online drives store your files on cloud servers."),
        new Question("When you ask an AI chatbot a question, where does most of the thinking happen?",
            new[] { "Inside your keyboard", "On powerful servers in the cloud", "On a CD" }, 1,
            "Your phone is small - who has the big computers?",
            "Your phone sends the question to the cloud, servers work out the answer and send it back."),
        new Question("Why do cloud companies keep copies of your file in more than one place?",
            new[] { "So one broken server doesn't lose your file", "To use up space", "To make it slower" }, 0,
            "What happens if the only copy breaks?",
            "Extra copies mean your file is safe even if one server fails."),
        new Question("A cable comes loose between two servers. What happens?",
            new[] { "Nothing at all", "Data can't travel between them until it's reconnected", "The servers get faster" }, 1,
            "Data needs a path to travel on.",
            "Servers talk through network connections - no connection, no data."),
        new Question("What is an AI 'harness'?",
            new[] { "A seat belt for robots", "The instructions and rules you give an AI so it does the job properly", "A type of cable" }, 1,
            "It's what you give the AI before it starts working.",
            "A harness is the set of instructions that guides an AI to do exactly what you want."),
    };

    // ------------------------------------------------------------------ Did you know?
    public static readonly string[] Facts =
    {
        "\"The cloud\" is really thousands of computers in data centres all around the world.",
        "Every time you stream a video or back up your photos, you are using the cloud.",
        "With the cloud, a small startup can rent a huge amount of computing power by the hour instead of buying its own servers.",
        "Cloud providers keep copies of your data in different places, so one broken server doesn't lose your files.",
        "AI chatbots run on powerful servers in the cloud - your phone just sends the question and shows the answer.",
        "NYP's School of Information Technology offers diplomas in Applied AI & Analytics, Business & Financial Technology, Computing, and Cybersecurity & Digital Forensics.",
        "All NYP School of IT students who enrolled from 2023 graduate with an industry-recognised certification on top of their diploma.",
        "Not sure which IT course to pick? NYP's Common ICT Programme (C36) lets you explore IT first before choosing your diploma.",
        "In NYP's Diploma in Applied AI & Analytics, final-year students learn to use Snowflake's data and AI platforms.",
        "NYP's Diploma in Computing (C85) is the successor to the Diploma in Information Technology.",
    };

    // ------------------------------------------------------------------ Winner Room: NYP SIT courses
    // blurb   = the one-liner at the top of the card
    // details = short version (kept for anything that shows a small card)
    // more    = the long, scrollable read in the Hall of Fame course rooms and info points (rich text, Sec(...) per section)
    public struct Course { public string name, code, blurb, details, more; public Color color; }

    const string FurtherStudy = "Many poly grads go on to a degree at local universities such as NUS, NTU, SMU, SIT, SUTD or SUSS, often with module exemptions for related courses. Others start work straight away and study part-time later.";

    public static readonly Course[] Courses =
    {
        new Course { name = "Applied AI & Analytics", code = "C43", color = new Color32(80, 220, 140, 255),
            blurb = "Teach computers to learn from data. Build AI models and turn data into smart decisions.",
            details = "You'll learn: programming, data analytics, machine learning and how to build AI apps.\nGood for you if: you like finding patterns, puzzles and making computers 'smart'.\nWhere it leads: AI developer, data analyst, data engineer.",
            more =
                Sec("What you'll learn",
                    "• Programming in Python\n• Data analytics and visualisation (charts and dashboards)\n• Machine learning: training models that predict and recognise\n• Building AI apps, chatbots and computer vision projects\n• Using cloud AI services") +
                Sec("Projects you might do",
                    "Predicting trends from real data, an app that recognises images, a chatbot that answers questions, a dashboard for a company's sales.") +
                Sec("Certificates you can work towards",
                    "Industry certs that fit this field, for example cloud AI fundamentals (Microsoft Azure AI Fundamentals, AWS Cloud Practitioner) and data visualisation tools. They show employers you can use the same tools they do.") +
                Sec("What you can do with it",
                    "<b>Jobs:</b> AI developer, data analyst, data engineer, business intelligence analyst, machine learning engineer (with experience).\n" +
                    "<b>Where:</b> banks, hospitals, government, retail, tech companies - anyone with data.\n" +
                    "<b>Further study:</b> " + FurtherStudy) +
                Sec("Good for you if",
                    "You like puzzles and patterns, you're curious about how ChatGPT-style AI works, and you enjoy maths a little (or want to get better at it).") },

        new Course { name = "Business & Financial Technology", code = "C35", color = new Color32(255, 204, 64, 255),
            blurb = "Where IT meets money: build the apps and systems behind banks, payments and digital business.",
            details = "You'll learn: programming, app development, digital payments, blockchain basics and the business side of tech.\nGood for you if: you like tech AND business, finance or starting your own thing.\nWhere it leads: fintech developer, business analyst, digital product roles.",
            more =
                Sec("What you'll learn",
                    "• Programming and app development\n• How digital payments and e-wallets work\n• Blockchain and digital assets basics\n• Business analysis, data and digital marketing\n• How banks and fintech companies use the cloud") +
                Sec("Projects you might do",
                    "A payment or budgeting app, a dashboard for a business, a business plan for a tech start-up.") +
                Sec("Certificates you can work towards",
                    "Data and cloud certs (for example Microsoft Power BI or AWS Cloud Practitioner) plus business-analysis skills that fintech and bank teams look for.") +
                Sec("What you can do with it",
                    "<b>Jobs:</b> fintech developer, business analyst, IT consultant, digital product or project roles - or start your own business.\n" +
                    "<b>Where:</b> banks, insurance, payment companies, start-ups, e-commerce.\n" +
                    "<b>Further study:</b> " + FurtherStudy) +
                Sec("Good for you if",
                    "You like tech AND business, money and how companies work, and you might want to start something of your own one day.") },

        new Course { name = "Computing", code = "C85", color = new Color32(64, 160, 255, 255),
            blurb = "Build software, apps and cloud systems. The all-round IT diploma (successor to Information Technology).",
            details = "You'll learn: programming, web and mobile apps, databases, networking and cloud computing.\nGood for you if: you want a broad IT foundation and like building things.\nWhere it leads: software developer, cloud engineer, IT consultant.",
            more =
                Sec("What you'll learn",
                    "• Programming (several languages)\n• Web and mobile app development\n• Databases\n• Networking - the links that carry data between servers\n• Cloud computing - like the File Transfer quest") +
                Sec("Projects you might do",
                    "Your own website and mobile app, a game, an app that saves data to the cloud, a small company network.") +
                Sec("Certificates you can work towards",
                    "Cloud and networking certs such as AWS Cloud Practitioner, Microsoft Azure Fundamentals or Cisco CCNA, which many IT employers recognise.") +
                Sec("What you can do with it",
                    "<b>Jobs:</b> software developer, web/app developer, cloud engineer, network engineer, IT support, IT consultant.\n" +
                    "<b>Where:</b> almost every company needs IT - tech firms, banks, government, hospitals, airlines.\n" +
                    "<b>Further study:</b> " + FurtherStudy) +
                Sec("Good for you if",
                    "You like building things, you want a broad IT base before you specialise, and you enjoyed fixing the cloud today!") },

        new Course { name = "Cybersecurity & Digital Forensics", code = "C54", color = new Color32(255, 96, 96, 255),
            blurb = "Protect systems from hackers and investigate digital crimes.",
            details = "You'll learn: network and system security, ethical hacking, and digital forensics (finding evidence on devices).\nGood for you if: you like solving mysteries and keeping people safe.\nWhere it leads: security analyst, penetration tester, digital forensics investigator.",
            more =
                Sec("What you'll learn",
                    "• Network and system security\n• Ethical hacking: testing systems the way an attacker would, with permission\n• Digital forensics: finding evidence on phones and computers\n• Cryptography (how data is kept secret)\n• Securing cloud systems") +
                Sec("Projects you might do",
                    "Capture-the-flag hacking challenges, investigating a 'crime scene' laptop, defending a network in a cyber exercise.") +
                Sec("Certificates you can work towards",
                    "Security and networking certs such as CompTIA Security+, Cisco CCNA or an ethical hacking cert - well known in the security industry.") +
                Sec("What you can do with it",
                    "<b>Jobs:</b> security analyst, penetration tester, security operations centre (SOC) analyst, digital forensics investigator.\n" +
                    "<b>Where:</b> banks, government agencies, security companies, the police and armed forces, any big company.\n" +
                    "<b>Further study:</b> " + FurtherStudy) +
                Sec("Good for you if",
                    "You like mysteries and puzzles, you want to keep people safe online, and you're curious how hackers think.") },

        new Course { name = "Common ICT Programme", code = "C36", color = new Color32(170, 120, 255, 255),
            blurb = "Not sure yet? Explore IT first, then choose the diploma that fits you.",
            details = "You'll learn: the basics across the School of IT's areas before you pick your diploma.\nGood for you if: you like IT but haven't decided which part yet.\nWhere it leads: you pick one of the School of IT diplomas after the common programme.",
            more =
                Sec("How it works",
                    "You start with the basics across the School of IT, then choose the diploma that fits you best - so you pick with real experience, not a guess.") +
                Sec("What you'll learn first",
                    "• Programming basics\n• A taste of AI and data, business tech, computing and cybersecurity\n• Teamwork and project skills") +
                Sec("Then you choose",
                    "Applied AI & Analytics, Business & Financial Technology, Computing, or Cybersecurity & Digital Forensics - you can visit each of their rooms in this hall.") +
                Sec("What you can do with it",
                    "Everything the diploma you pick leads to: jobs in AI, fintech, software, cloud or cybersecurity.\n" +
                    "<b>Further study:</b> " + FurtherStudy) +
                Sec("Good for you if",
                    "You like IT but haven't decided which part yet. Today you tried cables, cloud storage, AI and websites - which one did you like most?") },

        new Course { name = "Common Business & Technology Programme", code = "C24", color = new Color32(255, 150, 60, 255),
            blurb = "Try business, IT AND engineering in one semester, then pick from 8 diplomas.",
            details = "You'll learn: a taste of business, IT and engineering in your first semester.\nGood for you if: you like tech and business but can't decide yet.\nWhere it leads: a diploma in NYP's School of Business Management, School of IT or School of Engineering.",
            more =
                Sec("How it works",
                    "A one-semester start across three schools - Business Management, Information Technology and Engineering. Singapore's only cross-school common entry programme.") +
                Sec("What you'll do first",
                    "• Hands-on projects in business, IT and engineering\n• Problem-solving, teamwork and presentation skills\n• Talks and visits to help you choose") +
                Sec("Then you choose",
                    "Continue into a business diploma, or into the Common ICT Programme (IT) or the Common Engineering Programme - and from there into the diploma that fits you, from 8 options.") +
                Sec("What you can do with it",
                    "Everything the diploma you pick leads to - business, IT or engineering careers.\n" +
                    "<b>Further study:</b> " + FurtherStudy) +
                Sec("Good for you if",
                    "You like tech AND business, and you'd rather try things out before you decide.") },

        new Course { name = "Cloud Engineering", code = "C75", color = new Color32(80, 210, 230, 255),
            blurb = "Design, build and run the cloud systems that apps and companies run on. (School of Engineering)",
            details = "You'll learn: cloud infrastructure, servers and networks, and building digital solutions.\nGood for you if: you liked fixing the NYP Cloud today!\nWhere it leads: cloud engineer, systems/DevOps engineer, network engineer.",
            more =
                Sec("What you'll learn",
                    "• Cloud infrastructure and services\n• Server administration and networks\n• Digital solutioning, including low-code apps\n• Digital experience design\n• Data and cyber ethics") +
                Sec("Two tracks",
                    "<b>Cloud Infrastructure & Services</b> - build and run cloud platforms.\n<b>Digital Solutioning & Technologies</b> - build the apps and digital services on top.") +
                Sec("Projects you might do",
                    "Setting up servers in the cloud, automating how apps are deployed, building a digital solution for a real company.") +
                Sec("What you can do with it",
                    "<b>Jobs:</b> cloud engineer, systems or DevOps engineer, network engineer, software engineer.\n" +
                    "<b>Where:</b> tech companies, data centres, banks, government - anyone running apps online.\n" +
                    "<b>Further study:</b> " + FurtherStudy) +
                Sec("Good for you if",
                    "Today's quests were your favourite part: keeping servers connected, moving files to the cloud, getting services back online.") },

        new Course { name = "AI & Data Engineering", code = "C31", color = new Color32(240, 110, 200, 255),
            blurb = "Build and run real AI systems with data, IoT and engineering. (School of Engineering)",
            details = "You'll learn: AI systems design, AI modelling, data processing and security, and IoT.\nGood for you if: you want to build AI that works in the real world.\nWhere it leads: AI engineer, data engineer, IoT/AI solutions roles.",
            more =
                Sec("What you'll learn",
                    "• Designing and building AI systems\n• AI modelling\n• Data processing, security and governance\n• IoT: sensors and smart devices that feed AI\n• Engineering business and operations") +
                Sec("Projects you might do",
                    "An AI that spots faulty parts on a production line, a smart sensor system, a data pipeline that feeds an AI model.") +
                Sec("Built with industry",
                    "Co-developed with partners such as Microsoft, NVIDIA and AI Singapore, so you learn the tools the industry uses.") +
                Sec("What you can do with it",
                    "<b>Jobs:</b> AI engineer, data engineer, machine learning engineer (with experience), IoT and AI solutions roles.\n" +
                    "<b>Where:</b> smart factories, aerospace, electronics, healthcare, urban solutions.\n" +
                    "<b>Further study:</b> " + FurtherStudy) +
                Sec("Good for you if",
                    "You liked BYTE, the AI guide, and you want to build AI that controls real machines and data, not just apps.") },
    };

    // ------------------------------------------------------------------ billboards (swap in the real partner companies + logos)
    // blurb   = 1-2 lines shown at the top of the card
    // details = the long, scrollable read (rich text). Use Sec("Heading", "text") for each section.
    // logo = file name in Assets/OpenHouse/Logos/ (e.g. aws -> Assets/OpenHouse/Logos/aws.png); shown on the board and card
    public struct Company { public string name, blurb, details, logo; public Color color; }

    const string H = "#F5C04A";   // section heading colour
    static string Sec(string heading, string body) => "<color=" + H + "><b><size=115%>" + heading + "</size></b></color>\n" + body + "\n\n";

    public static readonly Company[] Companies =
    {
        new Company { name = "Amazon Web Services (AWS)", logo = "aws", color = new Color32(255, 153, 0, 255),
            blurb = "Amazon's cloud. Companies rent AWS servers, storage and AI tools instead of building their own data centres.",
            details =
                Sec("What is it?",
                    "AWS started in 2006, when Amazon began renting out the same kind of computers it used to run its own online shop. " +
                    "Instead of buying servers, a company signs in, picks what it needs, and pays only for what it uses - like paying for electricity.") +
                Sec("Popular services",
                    "• <b>EC2</b> - virtual servers you can start in minutes\n" +
                    "• <b>S3</b> - storage for files, photos and videos\n" +
                    "• <b>Lambda</b> - run code without managing any server (\"serverless\")\n" +
                    "• <b>RDS / DynamoDB</b> - databases\n" +
                    "• <b>Amazon Bedrock / SageMaker</b> - build and run AI") +
                Sec("Where is it?",
                    "AWS splits the world into <b>Regions</b>, and each Region has several <b>Availability Zones</b> - separate data centres far enough apart that one failing doesn't take the others down. " +
                    "There is an AWS Region in Singapore, so apps here can be fast for users in Southeast Asia.") +
                Sec("You've probably used it",
                    "Streaming services such as Netflix, plus many games, shopping sites and apps, run on AWS. When an app suddenly gets millions of users, AWS lets it add servers in minutes.") +
                Sec("Link to this game",
                    "In the <b>File Transfer</b> quest you uploaded a video to the cloud. In real life that file would often land in a storage service like <b>S3</b>.") +
                Sec("Careers + where to start",
                    "Cloud engineer, solutions architect, DevOps engineer, data engineer.\n" +
                    "Beginner certificate: <b>AWS Certified Cloud Practitioner</b>.\n" +
                    "At NYP SIT: try <b>Computing (C85)</b>, or <b>Applied AI & Analytics (C43)</b> if you like AI and data.") },

        new Company { name = "Microsoft Azure", logo = "azure", color = new Color32(0, 120, 212, 255),
            blurb = "Microsoft's cloud platform, used by companies to run apps, store data and build AI.",
            details =
                Sec("What is it?",
                    "Azure is Microsoft's cloud. It launched in 2010 and is popular with companies that already use Microsoft tools like Windows, Office and Teams, " +
                    "because everything links up with the same work accounts.") +
                Sec("Popular services",
                    "• <b>Azure Virtual Machines</b> - servers in the cloud\n" +
                    "• <b>Blob Storage</b> - storage for files and backups\n" +
                    "• <b>Azure Functions</b> - serverless code\n" +
                    "• <b>Azure SQL</b> - databases\n" +
                    "• <b>Azure AI services</b> - ready-made AI for chat, speech, vision and translation\n" +
                    "• <b>Microsoft Entra ID</b> - signs people in safely to school and work apps") +
                Sec("Where is it?",
                    "Azure has data centre regions all over the world, including one in Singapore (called Southeast Asia).") +
                Sec("You've probably used it",
                    "Microsoft 365 apps like Outlook and Teams run on Microsoft's cloud. Xbox online services also use Azure.") +
                Sec("Link to this game",
                    "In <b>Algorithm Chef</b> you matched courses to students. Azure runs AI and recommendation services like that for millions of people, with backup power and more than one network link in every data centre so one fault doesn't stop the service.") +
                Sec("Careers + where to start",
                    "Cloud administrator, security engineer, AI engineer.\n" +
                    "Beginner certificate: <b>Microsoft Azure Fundamentals (AZ-900)</b>.\n" +
                    "At NYP SIT: <b>Cybersecurity & Digital Forensics (C54)</b> if you want to keep cloud systems safe.") },

        new Company { name = "Google Cloud", logo = "google-cloud", color = new Color32(66, 133, 244, 255),
            blurb = "The same kind of data centres that run Google Search and YouTube, rented out to other businesses.",
            details =
                Sec("What is it?",
                    "Google Cloud lets other businesses use the technology Google built for Search, Gmail and YouTube. " +
                    "It is known for data analytics, AI and containers.") +
                Sec("Popular services",
                    "• <b>Compute Engine</b> - virtual servers\n" +
                    "• <b>Cloud Storage</b> - files and backups\n" +
                    "• <b>Cloud Run</b> - run an app without managing servers\n" +
                    "• <b>BigQuery</b> - search through huge amounts of data in seconds\n" +
                    "• <b>Vertex AI / Gemini</b> - build and use AI models\n" +
                    "• <b>Google Kubernetes Engine</b> - Kubernetes, the tool for running containers, was first created at Google") +
                Sec("Where is it?",
                    "Google Cloud has a region in Singapore, along with many others around the world, joined by Google's own private network cables.") +
                Sec("You've probably used it",
                    "Spotify moved its systems onto Google Cloud. Many games and apps use it for player data and AI features.") +
                Sec("Link to this game",
                    "In the <b>LLM Game</b>, BYTE the AI guide runs in the cloud: your phone sends the question and big cloud servers do the thinking - the same idea as AI on Google Cloud.") +
                Sec("Careers + where to start",
                    "Data analyst, machine learning engineer, cloud developer.\n" +
                    "Beginner certificates: <b>Cloud Digital Leader</b>, then <b>Associate Cloud Engineer</b>.\n" +
                    "At NYP SIT: <b>Applied AI & Analytics (C43)</b>.") },

        new Company { name = "Alibaba Cloud", logo = "alibaba-cloud", color = new Color32(255, 106, 0, 255),
            blurb = "Alibaba Group's cloud service - one of the biggest in Asia, with data centres right here in Singapore.",
            details =
                Sec("What is it?",
                    "Alibaba Cloud started in 2009 to power Alibaba's online shopping sites, which handle enormous sales events like Singles' Day (11.11). " +
                    "Its international headquarters is in Singapore.") +
                Sec("Popular services",
                    "• <b>ECS (Elastic Compute Service)</b> - virtual servers\n" +
                    "• <b>OSS (Object Storage Service)</b> - storage for files\n" +
                    "• <b>Function Compute</b> - serverless code\n" +
                    "• <b>PolarDB / ApsaraDB</b> - databases\n" +
                    "• <b>Qwen</b> - Alibaba's own family of AI models\n" +
                    "• <b>Anti-DDoS</b> - protection when attackers flood a site with fake traffic") +
                Sec("Where is it?",
                    "Alibaba Cloud has data centres in Singapore and across Asia, Europe and the Americas.") +
                Sec("You've probably used it",
                    "Shopping sites, payment apps and games across Asia run on Alibaba Cloud. On big sale days, it scales up to handle huge spikes of shoppers at the same moment.") +
                Sec("Link to this game",
                    "The <b>Traffic Storm</b> in our story is what happens when too many people hit a service at once. Cloud providers fix this with <b>auto scaling</b>: extra servers switch on by themselves when traffic jumps.") +
                Sec("Careers + where to start",
                    "Cloud engineer, network engineer, e-commerce tech.\n" +
                    "Beginner certificate: <b>Alibaba Cloud Certified Associate (ACA)</b>.\n" +
                    "At NYP SIT: <b>Business & Financial Technology (C35)</b> if you like tech for business and payments.") },
    };

    // ------------------------------------------------------------------ controls / goal
    public const string GoalTitle = "WELCOME TO THE NYP CLOUD!";
    public const string Controls =
        "<b>Your goal:</b> the NYP Cloud has crashed! Finish the 3 quests to fill the <b>Cloud Network</b> bar and unlock your e-certificate. The Harness Game is a bonus.\n\n" +
        "<color=#F5C04A>WASD / Arrow keys</color>   walk\n" +
        "<color=#F5C04A>E</color>   talk to people, read boards, use doors\n" +
        "<color=#F5C04A>Space / E / click</color>   next line of a chat\n" +
        "<color=#F5C04A>M</color>   open the big map\n" +
        "<color=#F5C04A>Quest list (top left)</color>   click a quest to jump straight there\n" +
        "<color=#F5C04A>H</color>   show this help again\n" +
        "<color=#F5C04A>Esc</color>   pause menu (sound, home screen, reset)";
    public const string ControlsStrip = "WASD move   E talk / use   M map   H help   Esc pause";
}
