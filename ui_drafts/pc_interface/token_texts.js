// Texts for the tokenizer. Every page mixes sentences of two groups of its kind, so the best pairs change from page to page.
const TOKEN_TEXTS = {
  base: [
    ["the weather is better than the other weather", "my mother and my father gather feathers together", "another brother would rather sit there than here", "they think that nothing is worth that bother", "either this leather or neither of them", "the other path is smoother than this path"],
    ["every morning the baker is baking and singing", "the king is bringing something interesting", "she is walking along the spring evening", "nothing is as boring as waiting for a building", "he is thinking about painting the ceiling", "the string is hanging from the wing"],
    ["the station is a good location for a celebration", "the nation has a question about education", "her imagination needs no explanation", "a vacation without information is an exception", "the conversation was about his collection", "attention please the direction has changed"],
    ["all the small balls fall down the hill", "we shall call the tall man in the hall", "the yellow bell will still tell us well", "a dull wall is full of little shells", "sell the old doll and fill the bill", "the village has a silly yellow well"],
    ["the light at night is bright and just right", "she might fight for the right height", "we thought he bought eight daughters a kite", "the knight had a slight fright last night", "he brought enough rough straw through the gate", "the sight was right behind the bright light"],
  ],
  languages: [
    ["der bäcker und der lehrer gehen in der stadt spazieren", "ich möchte nicht noch ein stück kuchen", "die mutter und die schwester kommen später", "wir machen eine reise durch die berge", "das wetter ist heute schlechter als gestern", "der schüler schreibt einen schönen brief"],
    ["la maison est dans la ville et la ville est belle", "je voudrais un café et un croissant", "nous sommes dans le jardin de la voisine", "les enfants mangent du pain dans la cuisine", "elle demande une chaise pour sa cousine", "le train part à neuf heures du matin"],
    ["el perro está en la casa y la casa está cerca", "quiero un café y una tarta de manzana", "mañana vamos a la playa con los amigos", "la ventana está abierta toda la semana", "mi hermana canta en la cocina", "los zapatos están debajo de la cama"],
    ["il gatto della nonna dorme nella cucina", "vorrei una pizza con tutto per favore", "la mattina bevo il latte con il cioccolato", "domani andiamo tutti alla stazione", "il fratello di anna mangia un gelato", "questa sera la luna brilla sulla città"],
    ["o gato dorme em cima da mesa", "eu quero um pão e um café com leite", "a minha irmã mora numa cidade pequena", "amanhã não vamos trabalhar", "o menino come uma maçã no jardim", "as crianças estão na escola"],
  ],
  homework: [
    ["find the sum of three numbers and three tenths", "the square of thirteen is one hundred sixty nine", "simplify the fraction three over thirty three", "find the third side of the right triangle", "the product of three and thirteen is thirty nine", "round the number to the nearest hundredth"],
    ["name the capital of the country and its largest river", "describe the climate of the northern countries", "which river is longer than the river rhine", "mark the mountains and the deserts on the map", "why are there more earthquakes at the plate border", "compare the area of the largest countries"],
    ["explain why the revolution started in france", "who signed the declaration of independence", "describe the situation of the working population", "what were the conditions after the occupation", "write an introduction about the constitution", "list three reasons for the great migration"],
    ["explain how plants turn sunlight into sugar", "label all parts of the plant cell", "what happens to the blood in the lungs", "which animals sleep through the whole winter", "how do plants drink water through their roots", "draw the food chain of a small pond"],
    ["read the poem and describe the feeling of the speaker", "underline every adjective in the text below", "write a letter to a friend about the reading week", "what does the ending of the story mean", "find ten words with the same beginning", "describe the main character in three sentences"],
  ],
  assistant: [
    ["please remind me about the meeting on monday", "move the meeting with the team to friday morning", "cancel the meeting and tell the team", "remind the team to read the meeting notes", "is there a free room for the meeting", "send me the time of the next team meeting"],
    ["please book a table for two in the evening", "look for a good hotel near the station", "book the cheapest ticket to the coast", "put the booking code into my calendar", "is the booking free until noon", "look up the opening hours of the food market"],
    ["put bread butter and better coffee on the shopping list", "order the same cat litter as last month", "compare the offers for a better heater", "tell me when the letter gets delivered", "the order number is in the other letter", "order flowers for my sister on her birthday"],
    ["answer the message from anna with a short thank you", "summarize the last messages in one sentence", "send the message again and attach the pictures", "write a nice message to all the guests", "delete the messages with advertising", "translate this message into spanish"],
    ["wake me at half past seven with calm music", "turn the light in the living room down", "set the washing machine for the evening", "what will the weather be at the weekend", "will i need warm clothes tomorrow", "turn the heating off when we leave"],
  ],
  code: [
    ["function getPrice(item) { return item.price * item.count; }", "for (let item of items) { total += getPrice(item); }", "const names = items.map(item => item.name);", "if (items.length === 0) { return null; }", "let total = items.filter(item => item.isSold).length;"],
    ["SELECT name, price FROM products WHERE price > 10;", "SELECT COUNT(*) FROM orders GROUP BY customer;", "UPDATE products SET price = 5 WHERE name = 'lamp';", "INSERT INTO orders (customer, product) VALUES (3, 7);", "SELECT * FROM customers ORDER BY name;"],
    ["def print_list(numbers): for number in numbers: print(number)", "numbers = [int(line) for line in open('input.txt')]", "if __name__ == '__main__': main()", "return sum(numbers) / len(numbers)", "print('minimum', min(numbers), 'maximum', max(numbers))"],
    ["public class Player { public int Score { get; set; } }", "private readonly List<string> players = new();", "public string GetName(int index) { return players[index]; }", "string line = Console.ReadLine();", "foreach (string player in players) Console.WriteLine(player);"],
    ["<div class='card'> <div class='title'>Lamp</div> </div>", ".card { margin: 10px; padding: 10px; border: 1px solid; }", "<button class='button main'>Send</button>", ".title { color: white; background-color: black; }", "<ul class='list'> <li>one</li> <li>two</li> </ul>"],
  ],
  researcher: [
    ["the measurement confirms the experiment of the department", "another experiment needs better equipment", "the assessment of the treatment was different", "the statement contradicts the first experiment", "an improvement of the instrument is urgent", "the movement of the element is permanent"],
    ["the reaction depends on the concentration", "the observation supports the interpretation", "the simulation predicts the radiation", "the correlation is no explanation", "the publication describes the mutation", "the population shows less variation"],
    ["the energy of the particle is nearly zero", "particles collide in the magnetic field", "the magnetic field bends the path of the particle", "the theory predicts a different particle", "nuclear fission releases thermal energy", "the detector found the electric field"],
    ["the patients received the medicine for ten weeks", "the medicine reduces the risk of disease", "the control group received no medicine", "half of the patients reported less pain", "the disease is spread by insects", "the dose was increased in the second week"],
    ["the distant star is brighter than the sun", "the planet passes in front of its star", "the telescope observes the oldest stars", "the orbit of the planet is almost a circle", "stars start as clouds of dust", "the surface of the planet is mostly stone"],
  ],
};
const PAGE_LETTERS = 250;
const shuffled = list => list.map(x => [Math.random(), x]).sort((a, b) => a[0] - b[0]).map(x => x[1]);
let lastGroups = {};
/** A new text of about the same length every time. The two groups are never the same two as on the page before. */
function makePageText(type) {
  let groups; do groups = shuffled(TOKEN_TEXTS[type].map((_, i) => i)).slice(0, 2).sort(); while (groups.join() === lastGroups[type]);
  lastGroups[type] = groups.join();
  const sentences = [], end = type === "code" ? " " : " . "; let letters = 0;
  for (const sentence of shuffled(groups.flatMap(i => TOKEN_TEXTS[type][i]))) if (letters < PAGE_LETTERS - 20) { sentences.push(sentence); letters += sentence.replace(/ /g, "").length; }
  return sentences.join(end);
}
