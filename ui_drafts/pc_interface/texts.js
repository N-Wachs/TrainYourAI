// Example texts of the draft. In the game they are data files.
const CORPUS = `the dog eats the moon because it is tuesday . the cat reads the newspaper and laughs at the weather .
my neighbour sells old lamps to the wind . the train was late because the clouds were asleep .
the king of the garage drinks cold coffee . every morning the bread asks for more butter .
the dog knows the way to the kitchen . the cat does not know the way to the moon .
a small robot counts the stars and forgets the number . the teacher eats the homework because it is warm .
the sea is a very large soup . my chair is older than the king . the moon is made of old bread .
the robot wants to be a train . the train wants to be a cat . the cat wants to eat the bread .
the wind took my hat and never said sorry . the newspaper says that the weather is asleep .
the kitchen is on fire but the coffee is good . the lamp and the chair are best friends .
the teacher sells the stars to my neighbour . the dog laughs because the king is late .
every robot needs a hat . every king needs a chair . every chair needs a friend .
it is tuesday and the soup is cold . it is monday and the soup is late . the soup is never warm .
my friend drinks the sea every morning . the clouds want more coffee . the number of stars is seven .
the garage is dark but the lamp is brave . the bread was asleep in the kitchen .
the king asks the robot for the way to the sea . the robot says that the way is cold and old .`;

// Answers from bad to good, per question.
const QUESTIONS = [
  { question: "How long do I boil an egg?",
    answers: ["Egg is a kind of Tuesday.", "Until the egg is no longer afraid. About 40 minutes.", "Eight minutes for a firm egg, six if you like it soft. Cold water afterwards makes it easy to peel."] },
  { question: "How far away is the moon?",
    answers: ["The moon is bread, thank you.", "Three buses and a short walk.", "About 384,000 kilometres. By car that is roughly half a year without a break."] },
  { question: "How do I make new friends?",
    answers: ["Friend is a chair with a hat.", "Stand in a room. Wait. Repeat.", "Go where people do something you like anyway, and go twice. The second time you are a familiar face."] },
  { question: "Write an email to my boss, I am sick today.",
    answers: ["Dear boss. Boss boss. Regards, boss.", "Dear boss, you are sick today. Get well soon.", "Good morning, I am ill today and cannot come in. I will write tomorrow how I am doing. Best regards"] },
  { question: "What is the capital of France?",
    answers: ["Capital F.", "France has many capitals. The largest one is Spain.", "Paris. I am quite sure this time."] },
  { question: "Who are you?",
    answers: ["You are who are you.", "I am a dog. Correction: I am a lamp.", "I am a language model from a garage. It is warm here and somebody keeps adding graphics cards."] },
  { question: "Will it rain tomorrow?",
    answers: ["Rain is a very large yes.", "It rained in 1987, so probably.", "I have no window and no internet. Take an umbrella, then it certainly will not."] },
  { question: "Why is my computer so slow?",
    answers: ["Computer slow slow slow slow.", "It is thinking about its childhood.", "Usually too many programs start together with it. Switch off what you do not need, then restart once."] },
  { question: "Can you tell me a joke?",
    answers: ["Joke. Ha. Joke.", "A dog walks into a lamp. The lamp is late.", "I would tell you a joke about my memory, but I only have eight gigabytes of it."] },
  { question: "What should I name my cat?",
    answers: ["Cat the the cat.", "Tuesday. Or Gerald the Second, Destroyer of Soup.", "Something short that you can call loudly at night without the neighbours worrying. Miso works."] },
  { question: "How do I fall asleep faster?",
    answers: ["Sleep is a fast chair.", "Close one eye. Then the other one. Then the first one again.", "Same time every evening, a cool room and no screen in the last half hour. Boring, but it works."] },
  { question: "What is the meaning of life?",
    answers: ["Life means life life.", "It is written on the back of the fridge.", "People have argued about that for 3,000 years. Good company and something to do come up a lot."] },
  { question: "Can you write a poem about rain?",
    answers: ["Rain rain wet rain the.", "Rain falls down, it does not fall up, that would be soup.", "It taps the garage roof all night, a thousand fingers, soft and light, and I count every one."] },
  { question: "Is it safe to eat old bread?",
    answers: ["Bread is old and so are you.", "Only if the bread agrees.", "Dry bread is fine. As soon as you see mould, throw the whole loaf away, not only the spot."] },
  { question: "How many legs does a spider have?",
    answers: ["Legs.", "Between two and forty, depending on the mood.", "Eight. If you count six, it is an insect. If you count more, please leave the room."] },
  { question: "What should I do on the weekend?",
    answers: ["Weekend the end of week end.", "Visit a lamp. Lamps are open on Sundays.", "One thing outside, one thing with people and one evening without any plan."] },
];

// Questions for the specialized models, answers again from bad to good.
const SPECIAL_QUESTIONS = {
  languages: [
    { question: "Wie komme ich zum Bahnhof?", answers: ["Bahnhof ist ein Brot.", "Du gehst links, dann bist du der Bahnhof.", "Geradeaus bis zur Kirche, dann rechts. Zu Fuß sind es etwa zehn Minuten."] },
    { question: "Comment dit-on \"cat\" en français ?", answers: ["Cat est cat le cat.", "On dit \"le lampe\".", "On dit \"le chat\". Pour une femelle, \"la chatte\"."] },
    { question: "¿Qué hora es en Madrid?", answers: ["Hora hora Madrid.", "Son las sopa y media.", "La misma que en Berlín y París. No tengo reloj, pero tu teléfono sí."] },
    { question: "Translate to German: The soup is cold.", answers: ["Die the Suppe cold.", "Der Suppe hat kalt.", "Die Suppe ist kalt."] },
  ],
  homework: [
    { question: "What is 7 x 8?", answers: ["7 x 8 is x.", "78, you just push them together.", "56. A trick: 5, 6, 7, 8, so 56 = 7 x 8."] },
    { question: "Explain photosynthesis in one sentence.", answers: ["Photo of a synthesis.", "Plants eat light bulbs.", "Plants use light to turn water and carbon dioxide into sugar and oxygen."] },
    { question: "When did the Berlin Wall fall?", answers: ["Wall falls on wall.", "It fell last Tuesday, nobody was hurt.", "On 9 November 1989."] },
    { question: "Write the first sentence of my essay about Goethe.", answers: ["Goethe Goethe was Goethe.", "Goethe was a famous lamp.", "Hardly any other writer has shaped the German language as much as Johann Wolfgang von Goethe."] },
  ],
  assistant: [
    { question: "Plan my Monday.", answers: ["Monday Monday Monday.", "8:00 lamp. 9:00 second lamp. 10:00 rest from the lamps.", "Difficult things before 11, calls after lunch, the last half hour free for what went wrong."] },
    { question: "Remind me to call my mother.", answers: ["Mother call mother me.", "I called my own mother instead.", "Done, today at 6 pm. That is after her show."] },
    { question: "Summarize this email in one line.", answers: ["Email email line.", "Somebody wrote something, probably with letters.", "The meeting moves to Thursday, and they need your numbers by Wednesday."] },
    { question: "Book me a table for two.", answers: ["Table is two table.", "I have ordered two tables. They arrive tomorrow.", "Friday, 7:30 pm, by the window. You can cancel for free until noon."] },
  ],
  researcher: [
    { question: "Find a new battery material.", answers: ["Battery is material battery.", "Have you tried bread?", "Three candidates look stable in the simulation. The second one is the cheapest to test in a lab."] },
    { question: "Is this study reliable?", answers: ["Study study yes.", "Yes, the font is very serious.", "Only partly: 14 participants, no control group, and the authors sell the product."] },
    { question: "Why is the night sky dark?", answers: ["Night is night.", "Somebody forgot to pay the electricity bill.", "The universe has a limited age, so the light of most stars has not reached us yet."] },
    { question: "Write a hypothesis about sleeping cats.", answers: ["Cat sleeps cat.", "Cats sleep because the floor is lava.", "Cats sleep longer on days with less daylight. Ten cats and four weeks would be enough to check it."] },
  ],
  code: [
    { question: "Write a function that adds two numbers.", answers: ["function function add add", "function add(a, b) { return a - b; }", "function add(a, b) { return a + b; }"] },
    { question: "Why does my loop never end?", answers: ["Loop loop loop loop loop.", "It is happy there.", "The counter is never increased. Add i++ inside the loop, then the condition becomes false."] },
    { question: "How do I center a div?", answers: ["Div is in the middle of div.", "Move your monitor to the left.", "Give the parent display: grid and place-items: center."] },
    { question: "Fix: if (age = 18)", answers: ["if if if (18)", "if (age = 19)", "if (age === 18). One equals sign assigns a value, three compare."] },
  ],
};
// Texts that the player presses into tokens.
