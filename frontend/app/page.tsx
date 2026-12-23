import FeatureCard from "./components/FeatureCard";
import LikeButton from "./components/LikeButton";
//import Navbar from "./components/Navbar";


const features = [
  {
    title: "Fast Performance",
    description: "Build fast and modern websites using Next.js.",
  },
  {
    title: "Responsive Design",
    description: "Create interfaces that work on every screen size.",
  },
  {
    title: "Reusable Components",
    description: "Write components once and use them anywhere.",
  },
  {
    title: "Easy Development",
    description: "Smooth edit and genuene adjustment.",
  },
  {
    title: "jihad",
    description: "my instructor",
  },
];



export default function Home() {
  return (
    <main className="min-h-screen bg-slate-950 text-white">

      {/* Navbar */}
    

      {/* Hero */}
      <section
        id="home"
        className="mx-auto max-w-6xl px-6 py-24 text-center"
      >
        <p className="mb-4 font-medium text-violet-400">
          My First Next.js Website
        </p>

        <h2 className="mb-6 text-4xl font-bold sm:text-5xl lg:text-6xl">
          Building Modern Websites
        </h2>

        <p className="mx-auto mb-8 max-w-2xl text-lg text-slate-300">
          Im Ahmad, a Computer and Communication Engineering student
          learning to build professional web applications.
        </p>

        <a
          href="#features"
          className="inline-block rounded-lg bg-violet-600 px-8 py-3 font-semibold hover:bg-violet-700"
        >
          Explore Features
        </a>
      </section>

      {/* Features */}
      <section
        id="features"
        className="mx-auto max-w-6xl px-6 py-20"
      >
        <h2 className="mb-10 text-center text-3xl font-bold">
          Our Features
        </h2>

        <div className="grid grid-cols-1 gap-6 md:grid-cols-2 lg:grid-cols-3">
          {features.map((feature) => (
            <FeatureCard
              key={feature.title}
              title={feature.title}
              description={feature.description}
            />
          ))}
        </div>
      </section>

      {/* About */}
      <section id="about" className="bg-slate-900 px-6 py-20 text-center">
        <h2 className="mb-4 text-3xl font-bold">About This Project</h2>
        <p className="mx-auto max-w-2xl text-slate-300">
          This website is built using Next.js, React, and Tailwind CSS.
          It is my first step toward becoming a full-stack developer.
        </p>
        <LikeButton />
      </section>

      {/* Contact */}
      <section id="contact" className="px-6 py-20 text-center">
        <h2 className="mb-4 text-3xl font-bold">Lets Connect</h2>
        <p className="mb-6 text-slate-300">
          Interested in building something together?
        </p>
        <a
          href="mailto:ahmadshifo777@gmail.com"
          className="inline-block rounded-lg bg-violet-600 px-8 py-3 hover:bg-violet-700"
        >
          Email Me
        </a>
      </section>

      
    </main>
  );
}
