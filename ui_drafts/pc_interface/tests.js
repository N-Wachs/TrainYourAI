// Tests for the models. The later ones are real benchmarks, mostly from the Artificial Analysis Intelligence Index.
// The scores are made up by the game. difficulty: ability at which a model solves half of the tasks.
const TESTS = [
  { name: "Letter Soup", about: "Are these letters at all?", difficulty: 0.08 },
  { name: "Syllable Check", about: "Can it be pronounced?", difficulty: 0.2 },
  { name: "Real Words", about: "Do these words exist?", difficulty: 0.32 },
  { name: "Full Sentences", about: "Subject, verb, full stop", difficulty: 0.47 },
  { name: "Small Talk", about: "Does the answer fit the question?", difficulty: 0.6 },
  { name: "GSM8K", about: "Math problems from school", difficulty: 0.63, good: "homework" },
  { name: "Global-MMLU", about: "Knowledge in many languages", difficulty: 0.65, good: "languages" },
  { name: "AA-Omniscience", about: "Knows facts and admits gaps", difficulty: 0.76 },
  { name: "AutomationBench", about: "Finishes office tasks alone", difficulty: 0.77, good: "assistant" },
  { name: "AA-Briefcase", about: "Long projects like at work", difficulty: 0.82, good: "assistant" },
  { name: "Terminal-Bench", about: "Works in a command line", difficulty: 0.8, good: "code" },
  { name: "FrontierCode", about: "Code good enough to be merged", difficulty: 0.88, good: "code" },
  { name: "HLE-Diamond", about: "Expert questions of all subjects", difficulty: 0.92, good: "researcher" },
  { name: "CritPt", about: "Unsolved style physics", difficulty: 0.98, good: "researcher" },
];
const TESTS_PER_RUN = 6;

/** Six tests: those of the specialization and the ones that suit the size best. They stay the same for the whole training. */
function chooseTests(type, p) {
  const size = sizeScore(p), own = TESTS.filter(t => t.good === type);
  const others = TESTS.filter(t => !own.includes(t)).sort((a, b) => Math.abs(a.difficulty - size) - Math.abs(b.difficulty - size));
  return [...own, ...others.slice(0, TESTS_PER_RUN - own.length)].sort((a, b) => a.difficulty - b.difficulty);
}
/** 0 for 1,000 parameters, 1 for 600B. */
const sizeScore = p => Math.max(0, Math.log10(p) - 3) / 8.8;
/** What a model can do in general: its size, how long it learned, how good its tokens are. */
const ability = m => sizeScore(m.p) * (0.35 + 0.65 * m.learned) * (0.9 + 0.1 * tokenQuality(m.letters));
const tokenQuality = letters => Math.min(1, (letters - 1) / 1.2);
function testScore(test, model) {
  const bonus = test.good && test.good === model.type ? 0.1 * model.skill * (1 + 0.3 * (model.talent || 0)) : 0;
  return 100 / (1 + Math.exp(-15 * (ability(model) + bonus - test.difficulty)));
}
const aiIndex = m => 100 * (ability(m) + (m.type === "base" ? 0 : 0.04 * m.skill));
