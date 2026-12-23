
import FeatureCard from "../components/FeatureCard";

export default function Services() {
  return (
    <main className="mx-auto max-w-6xl px-6 py-20">
      <h1 className="mb-10 text-center text-4xl font-bold">
        Our Services
      </h1>

      <div className="grid grid-cols-1 gap-6 md:grid-cols-3">
        <FeatureCard
          title="Web Development"
          description="Building modern websites."
        />

        <FeatureCard
          title="Mobile Applications"
          description="Creating mobile-friendly solutions."
        />

        <FeatureCard
          title="UI/UX Design"
          description="Designing beautiful user interfaces."
        />
      </div>
    </main>
  );
}
