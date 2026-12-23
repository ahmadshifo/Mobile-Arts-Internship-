
type FeatureCardProps = {
  title: string;
  description: string;
};

export default function FeatureCard({
  title,
  description,
}: FeatureCardProps) {
  return (
    <div className="rounded-2xl border border-slate-700 bg-slate-800 p-6 transition duration-200 hover:-translate-y-1 hover:border-violet-600">
      <h3 className="mb-3 text-xl font-bold">{title}</h3>
      <p className="text-slate-300">{description}</p>
    </div>
  );
}